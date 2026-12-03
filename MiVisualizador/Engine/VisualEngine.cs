using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MiVisualizador.Effects;

namespace MiVisualizador;

/// <summary>
/// Corazón compartido: analiza el audio una vez por fotograma, sabe qué canción suena,
/// calcula la paleta y avisa a todas las ventanas (widgets, panel, pantalla completa) para que dibujen.
/// </summary>
internal sealed class VisualEngine
{
    public AppSettings Settings { get; }
    public AudioCapture Audio { get; }
    public MediaInfoService Media { get; }
    public SpectrumAnalyzer Analyzer { get; } = new();

    public MediaSnapshot? Song { get; private set; }
    public BitmapSource? Art { get; private set; }
    /// <summary>La portada a 24 px: estirada con filtro lineal parece difuminada.</summary>
    public BitmapSource? ArtTiny { get; private set; }
    public Palette CoverPalette { get; private set; } = Palette.Aurora;
    public Palette Palette { get; private set; } = Palette.Aurora;

    public double Time { get; private set; }
    public double Dt { get; private set; } = 1 / 60.0;

    /// <summary>Después de analizar el audio, en el hilo de la interfaz.</summary>
    public event Action? Frame;
    public event Action? SongChanged;
    public event Action? LookChanged;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<object> _users = new();
    private readonly DispatcherTimer _coverTimer;
    private readonly HashSet<IntPtr> _coveredMonitors = new();
    private bool _hooked;
    private double _last;

    public VisualEngine(AppSettings settings, AudioCapture audio, MediaInfoService media)
    {
        Settings = settings;
        Audio = audio;
        Media = media;
        Media.Changed += snap => System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => SetSong(snap));
        _coverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _coverTimer.Tick += (_, _) => RefreshCoveredMonitors();
        _coverTimer.Start();
        ApplyAudioSettings();
        RefreshPalette();
        SetSong(media.Current);
    }

    public void Fill(VisualContext c)
    {
        c.Audio = Analyzer.Frame;
        c.Palette = Palette;
        c.Media = Song;
        c.Art = Art;
        c.Dt = Dt;
        c.Time = Time;
    }

    // ------------------------------------------------------------------
    //  Bucle: corre solo mientras alguien lo necesita
    // ------------------------------------------------------------------

    public void AddUser(object who)
    {
        _users.Add(who);
        Hook();
    }

    public void RemoveUser(object who)
    {
        _users.Remove(who);
        Hook();
    }

    private void Hook()
    {
        bool run = _users.Count > 0;
        if (run && !_hooked)
        {
            _last = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
            _hooked = true;
        }
        else if (!run && _hooked)
        {
            CompositionTarget.Rendering -= OnRendering;
            _hooked = false;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _clock.Elapsed.TotalSeconds;
        double fps = Math.Clamp(Settings.System.MaxFps, 15, 240);
        if (Settings.System.SaveWhenSilent && !Audio.IsSoundActive) fps = Math.Min(fps, 20);
        double dt = now - _last;
        if (dt < 1.0 / fps - 0.002) return;
        _last = now;
        Dt = Math.Min(dt, 0.1);
        Time += Dt;
        Analyzer.Update(Audio, Dt);
        Frame?.Invoke();
    }

    /// <summary>Solo para pruebas: avanza un fotograma sin leer el audio (lo rellena quien llama).</summary>
    public void ManualFrame(double dt)
    {
        Dt = dt;
        Time += dt;
        Frame?.Invoke();
    }

    // ------------------------------------------------------------------
    //  Ajustes
    // ------------------------------------------------------------------

    public void ApplyAudioSettings()
    {
        var a = Settings.Audio;
        Analyzer.Sensitivity = a.Sensitivity;
        Analyzer.Smoothing = a.Smoothing;
        Analyzer.BeatSensitivity = a.BeatSensitivity;
        Audio.SetDevice(a.DeviceId);
    }

    public void RefreshPalette()
    {
        Palette = Settings.MoodSync && Art != null ? CoverPalette : Palette.ByTheme(Settings.Theme, Settings.CustomHue);
        LookChanged?.Invoke();
    }

    /// <summary>Paleta para la pantalla completa: "cover" usa la portada.</summary>
    public Palette PaletteFor(string colors) =>
        colors == "cover" ? (Art != null ? CoverPalette : Palette.Aurora) : Palette.ByTheme(colors, Settings.CustomHue);

    // ------------------------------------------------------------------
    //  Canción
    // ------------------------------------------------------------------

    private void SetSong(MediaSnapshot? snap)
    {
        bool artChanged = !ReferenceEquals(snap?.Art, Song?.Art);
        Song = snap;
        if (artChanged || (snap != null && Art == null))
        {
            Art = Load(snap?.Art, 720);
            ArtTiny = Load(snap?.Art, 24);
            CoverPalette = Palette.FromArt(Art);
            RefreshPalette();
        }
        SongChanged?.Invoke();
    }

    private static BitmapSource? Load(byte[]? data, int width)
    {
        if (data == null || data.Length == 0) return null;
        try
        {
            var bmp = new BitmapImage();
            using var ms = new MemoryStream(data);
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = width;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------------------
    //  Pantallas tapadas por un programa maximizado o en pantalla completa
    // ------------------------------------------------------------------

    public bool IsMonitorCovered(IntPtr monitor) => _coveredMonitors.Contains(monitor);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private void RefreshCoveredMonitors()
    {
        _coveredMonitors.Clear();
        if (!Settings.System.PauseWhenCovered) return;
        uint myPid = (uint)Environment.ProcessId;
        IntPtr foreground = GetForegroundWindow();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (pid == myPid) return true;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;
            string cls = Native.ClassNameOf(h);
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            // Capas invisibles del sistema y superposiciones (teclado táctil, NVIDIA, etc.) no tapan nada:
            // dejan pasar los clics o no se pueden activar.
            long ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & (Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | 0x20 /* TRANSPARENT */)) != 0) return true;

            IntPtr mon = Native.MonitorFromWindow(h, Native.MONITOR_DEFAULTTONEAREST);
            var mi = new Native.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFO>() };
            if (!Native.GetMonitorInfo(mon, ref mi) || !Native.GetWindowRect(h, out var r)) return true;
            var m = mi.rcMonitor;
            bool full = r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
            // Tapa: una ventana maximizada, o un juego/vídeo a pantalla completa que está en primer plano.
            if (Native.IsZoomed(h) || (full && h == foreground)) _coveredMonitors.Add(mon);
            return true;
        }, IntPtr.Zero);
    }
}
