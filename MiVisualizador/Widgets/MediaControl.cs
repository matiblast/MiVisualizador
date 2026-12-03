using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace MiVisualizador.Widgets;

/// <summary>
/// Línea de tiempo y botones (anterior / pausa / siguiente) de lo que suena, vía los controles
/// multimedia del sistema. Independiente de MediaInfoService: tiene su propio gestor de sesiones.
/// </summary>
internal static class MediaControl
{
    private static readonly object Gate = new();
    private static GlobalSystemMediaTransportControlsSessionManager? _manager;
    private static Timer? _poll;
    private static int _started;

    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static TimeSpan _duration;
    // Reloj propio: posición de referencia y momento (en Clock) en que se tomó. Solo se corrige si se desvía.
    private static double _anchorPos;
    private static double _anchorAt;
    private static TimeSpan _lastRawPos = TimeSpan.MinValue;
    private static DateTimeOffset _lastRawStamp;
    private static GlobalSystemMediaTransportControlsSession? _hooked;
    private static bool _playing;
    private static double _rate = 1;
    private static bool _hasSession;
    private static bool _canPrev, _canNext, _canToggle;
    private static string _title = "", _artist = "";
    private static DateTime _propsStampUtc;
    private static GlobalSystemMediaTransportControlsSession? _propsSession;

    /// <summary>Título y artista actuales (se leen cada pocos segundos o al cambiar de sesión).</summary>
    public static (string Title, string Artist) Song { get { lock (Gate) return (_title, _artist); } }

    public static void EnsureStarted()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1) return;
        _ = StartAsync();
    }

    private static async Task StartAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => Refresh();
            Refresh();
            _poll = new Timer(_ => Refresh(), null, 500, 500);
        }
        catch
        {
            // Sin controles multimedia: los widgets muestran la barra vacía.
        }
    }

    private static GlobalSystemMediaTransportControlsSession? Session()
    {
        try { return _manager?.GetCurrentSession(); }
        catch { return null; }
    }

    private static void Refresh()
    {
        var s = Session();
        lock (Gate)
        {
            _hasSession = s != null;
            if (s == null)
            {
                _duration = TimeSpan.Zero;
                _anchorPos = 0;
                _playing = false;
                _title = _artist = "";
                _propsSession = null;
                return;
            }
            bool wasPlaying = _playing;
            try
            {
                var pi = s.GetPlaybackInfo();
                _playing = pi.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                _rate = pi.PlaybackRate is double r && r > 0 ? r : 1;
                var ctl = pi.Controls;
                _canPrev = ctl.IsPreviousEnabled;
                _canNext = ctl.IsNextEnabled;
                _canToggle = ctl.IsPlayPauseToggleEnabled || ctl.IsPlayEnabled || ctl.IsPauseEnabled;
            }
            catch
            {
                _playing = false;
            }
            try
            {
                var tl = s.GetTimelineProperties();
                var dur = tl.EndTime - tl.StartTime;
                var raw = tl.Position - tl.StartTime;
                double now = Clock.Elapsed.TotalSeconds;
                bool rawChanged = raw != _lastRawPos || tl.LastUpdatedTime != _lastRawStamp;
                _lastRawPos = raw;
                _lastRawStamp = tl.LastUpdatedTime;

                // Lo que dice la app, adelantado por el tiempo transcurrido si su marca de tiempo es creíble.
                double reported = raw.TotalSeconds;
                double age = (DateTimeOffset.UtcNow - tl.LastUpdatedTime).TotalSeconds;
                if (_playing && age > -1 && age < 20) reported += Math.Max(0, age) * _rate;

                double predicted = _anchorPos + (wasPlaying ? (now - _anchorAt) * _rate : 0);
                bool jump = Math.Abs(reported - predicted) > 0.6;
                if (dur != _duration || wasPlaying != _playing || (rawChanged && jump))
                {
                    _anchorPos = reported;
                    _anchorAt = now;
                }
                else if (!_playing)
                {
                    _anchorPos = predicted;
                    _anchorAt = now;
                }
                _duration = dur;
            }
            catch
            {
                _duration = TimeSpan.Zero;
            }

            // Avisos inmediatos de la app (saltos, pausa, cambio de canción).
            if (!ReferenceEquals(s, _hooked))
            {
                if (_hooked != null)
                {
                    try { _hooked.TimelinePropertiesChanged -= OnChanged; _hooked.PlaybackInfoChanged -= OnPlayback; } catch { }
                }
                _hooked = s;
                try { s.TimelinePropertiesChanged += OnChanged; s.PlaybackInfoChanged += OnPlayback; } catch { }
            }
        }

        // Título y artista: al cambiar de sesión o cada 3 s.
        if (!ReferenceEquals(s, _propsSession) || (DateTime.UtcNow - _propsStampUtc).TotalSeconds >= 3)
        {
            _propsSession = s;
            _propsStampUtc = DateTime.UtcNow;
            _ = ReadSongAsync(s);
        }
    }

    private static void OnChanged(GlobalSystemMediaTransportControlsSession s, TimelinePropertiesChangedEventArgs e) => Refresh();
    private static void OnPlayback(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e) => Refresh();

    private static async Task ReadSongAsync(GlobalSystemMediaTransportControlsSession s)
    {
        try
        {
            var p = await s.TryGetMediaPropertiesAsync();
            lock (Gate)
            {
                _title = p?.Title ?? "";
                _artist = p?.Artist ?? "";
            }
        }
        catch
        {
            // La sesión puede cerrarse mientras se lee.
        }
    }

    public static bool HasSession { get { lock (Gate) return _hasSession; } }
    public static bool IsPlaying { get { lock (Gate) return _playing; } }
    public static bool CanPrevious { get { lock (Gate) return _canPrev; } }
    public static bool CanNext { get { lock (Gate) return _canNext; } }
    public static bool CanToggle { get { lock (Gate) return _canToggle; } }

    /// <summary>Posición y duración en segundos (0, 0 si la app no publica la línea de tiempo).</summary>
    public static (double Position, double Duration) Timeline
    {
        get
        {
            lock (Gate)
            {
                double dur = _duration.TotalSeconds;
                if (dur <= 0.5) return (0, 0);
                double pos = _anchorPos + (_playing ? (Clock.Elapsed.TotalSeconds - _anchorAt) * _rate : 0);
                return (Math.Clamp(pos, 0, dur), dur);
            }
        }
    }

    public static void Previous() => Run(s => s.TrySkipPreviousAsync().AsTask());
    public static void Next() => Run(s => s.TrySkipNextAsync().AsTask());
    public static void TogglePlayPause()
    {
        lock (Gate)
        {
            // Fija el reloj en la posición actual antes de cambiar de estado (respuesta inmediata en pantalla).
            double now = Clock.Elapsed.TotalSeconds;
            if (_playing) _anchorPos += (now - _anchorAt) * _rate;
            _anchorAt = now;
            _playing = !_playing;
        }
        Run(s => s.TryTogglePlayPauseAsync().AsTask());
    }

    private static void Run(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> action)
    {
        var s = Session();
        if (s == null) return;
        _ = Task.Run(async () =>
        {
            try { await action(s); } catch { }
            await Task.Delay(350);
            Refresh();
        });
    }

    public static string Format(double seconds)
    {
        if (seconds <= 0 || double.IsNaN(seconds)) return "0:00";
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }
}
