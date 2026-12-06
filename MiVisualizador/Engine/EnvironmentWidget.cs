using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MiVisualizador.Effects;

namespace MiVisualizador;

/// <summary>Un mundo de Entornos: su escena, sus colores y cómo se describe.</summary>
internal sealed record EnvMood(string Id, string Label, string Hint, string Scene, Color[] Stops);

/// <summary>
/// Entornos: un mundo entero detrás de los iconos que lee la música y se elige solo.
/// Mientras suena una canción lleva una lectura lenta de cuatro cosas (lo lleno que suena, lo rápido
/// que llegan los golpes, el brillo y la pegada) y se queda con el mundo más cercano. Cada canción
/// nueva se lee de nuevo; a mitad de canción solo cambia si la música cambió de verdad, y cada cambio
/// es un fundido lento.
/// </summary>
internal sealed class EnvironmentWidget : ScreenWidget
{
    private static Color H(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static readonly EnvMood[] Moods =
    {
        new("calm", "Calma", "Flotante, ambiental", "drift", new[] { H("#bae6fd"), H("#a5b4fc"), H("#f5d0fe") }),
        new("dreamy", "Soñador", "Lento y espacioso", "galaxy", new[] { H("#c4b5fd"), H("#818cf8"), H("#f0abfc") }),
        new("moody", "Melancólico", "Oscuro, grave y pesado", "rain", new[] { H("#94a3b8"), H("#60a5fa"), H("#a78bfa") }),
        new("groove", "Groove", "Pulso cálido y constante", "ripples", new[] { H("#fde68a"), H("#fb923c"), H("#f472b6") }),
        new("drive", "Ruta", "Impulso a medio tempo", "horizon", new[] { H("#f472b6"), H("#c084fc"), H("#22d3ee") }),
        new("energetic", "Enérgico", "Geometría de neón", "tunnel", new[] { H("#22d3ee"), H("#a855f7"), H("#f43f5e") }),
        new("intense", "Intenso", "A toda velocidad", "warp", new[] { H("#facc15"), H("#f43f5e"), H("#a855f7") }),
    };

    public const string AutoHint = "Lee cada canción y elige el mundo";
    private static readonly string[] ModeNames = BuildModes();
    private static string[] BuildModes()
    {
        var m = new string[Moods.Length + 1];
        m[0] = "Automático";
        for (int i = 0; i < Moods.Length; i++) m[i + 1] = Moods[i].Label;
        return m;
    }

    /// <summary>Los ajustes de Entornos (los pone el controlador al arrancar).</summary>
    public static Func<EnvConfig>? Config;
    /// <summary>Lo que está haciendo ahora el Entorno del escritorio (para el texto del panel).</summary>
    public static EnvMood? LiveMood;
    public static bool LiveAuto;
    public static event Action? LiveMoodChanged;

    /// <summary>0 = en el escritorio; 1 = tarjeta del panel; 2 = vista previa grande del panel.</summary>
    public int Preview { get; set; }

    public override string Id => "environments";
    public override string Name => "Entornos";
    public override string Subtitle => "Un mundo que escucha";
    public override string[] Modes => ModeNames;

    // ---- Mundos ----
    private readonly Dictionary<string, EnvScene> _scenes = new()
    {
        ["drift"] = new EnvDrift(), ["galaxy"] = new EnvGalaxy(), ["rain"] = new EnvRain(), ["ripples"] = new EnvRipples(),
        ["horizon"] = new EnvHorizon(), ["tunnel"] = new EnvTunnel(), ["warp"] = new EnvWarp(),
    };
    private readonly EnvFrame _f = new();
    private EnvMood _current = Moods[0];
    private Color[] _theme = Moods[0].Stops;
    private EnvMood? _fading;
    private Color[] _fadingTheme = Moods[0].Stops;
    private double _fadeStart;
    private const double FadeMs = 2600;
    private int _lastMode = -1;
    private string _lastColors = "";
    private Palette? _lastPalette;
    private BitmapSource? _lastArt;
    private Color[]? _artStops;

    // ---- Lectura de la música ----
    private const double FirstReadMs = 6000, RereadMs = 14000;
    private static readonly Dictionary<string, double[]> Prototypes = new()
    {
        ["calm"] = new[] { 0.2, 0.08, 0.36, 0.12 },
        ["dreamy"] = new[] { 0.3, 0.2, 0.56, 0.16 },
        ["moody"] = new[] { 0.32, 0.3, 0.22, 0.26 },
        ["groove"] = new[] { 0.4, 0.5, 0.36, 0.4 },
        ["drive"] = new[] { 0.46, 0.6, 0.46, 0.46 },
        ["energetic"] = new[] { 0.52, 0.66, 0.52, 0.62 },
        ["intense"] = new[] { 0.6, 0.78, 0.4, 0.78 },
    };
    private static readonly double[] Weights = { 1.3, 1.6, 0.9, 1 };
    private double _fullness = 0.2, _bright = 0.4, _punch = 0.1, _levelAvg;
    private readonly Queue<double> _beats = new();
    private double _heard, _nextCheckAt = FirstReadMs;
    private string? _pending;
    private string _lastSong = "";
    private double _idleMix = 1;
    private double _timeMs;

    public static EnvMood MoodById(string id)
    {
        foreach (var m in Moods) if (m.Id == id) return m;
        return Moods[0];
    }

    private static EnvConfig Cfg => Config?.Invoke() ?? new EnvConfig();

    private static double Ease(double value, double target, double seconds, double step) =>
        value + (target - value) * (1 - Math.Exp(-(step / 60) / seconds));

    private void Listen(double step, double live, AudioFrame a, double level)
    {
        if (live < 0.5) return;
        double sum = 0;
        for (int i = 0; i < _f.Bands.Length; i++) sum += _f.Bands[i];
        _fullness = Ease(_fullness, sum / _f.Bands.Length, 5, step);
        _bright = Ease(_bright, _f.Treble / (_f.Bass + _f.Treble + 0.001), 6, step);
        _levelAvg = Ease(_levelAvg, level, 1.5, step);
        _punch = Ease(_punch, Math.Min(1, Math.Abs(level - _levelAvg) * 4), 4, step);
        if (a.Beat) _beats.Enqueue(_timeMs);
        while (_beats.Count > 0 && _beats.Peek() < _timeMs - 12000) _beats.Dequeue();
        _heard += step * 16.667;
    }

    private EnvMood Classify()
    {
        double perMinute = _beats.Count * 5;
        double[] features = { _fullness, Math.Min(1, perMinute / 200), _bright, _punch };
        string best = "calm";
        double bestD = double.MaxValue;
        foreach (var (id, proto) in Prototypes)
        {
            double d = 0;
            for (int i = 0; i < proto.Length; i++) d += Weights[i] * (features[i] - proto[i]) * (features[i] - proto[i]);
            if (d < bestD) { bestD = d; best = id; }
        }
        return MoodById(best);
    }

    private void Consider(EnvConfig cfg)
    {
        if (_heard < _nextCheckAt) return;
        _nextCheckAt = _heard + RereadMs;
        bool firstRead = _nextCheckAt <= FirstReadMs + RereadMs;
        var next = Classify();
        if (next.Id == _current.Id) { _pending = null; return; }
        // La primera lectura de una canción cambia enseguida. Después la música tiene que coincidir
        // dos veces, para que un puente tranquilo no dé vuelta todo el cuarto.
        if (firstRead || _pending == next.Id)
        {
            _pending = null;
            GoTo(next);
        }
        else if (cfg.Adapt) _pending = next.Id;
    }

    private void GoTo(EnvMood mood)
    {
        if (mood.Id == _current.Id) return;
        if (mood.Scene != _current.Scene)
        {
            _fading = _current;
            _fadingTheme = _theme;
            _fadeStart = _timeMs;
            _scenes[mood.Scene].Wake(_timeMs);
        }
        _current = mood;
        _theme = ThemeFor(mood, _ctxPalette, _ctxArt);
        Report();
    }

    private void Report()
    {
        if (Preview != 0) return;
        LiveMood = _current;
        LiveAuto = Mode == 0;
        LiveMoodChanged?.Invoke();
    }

    private Palette? _ctxPalette;
    private BitmapSource? _ctxArt;

    private Color[] ThemeFor(EnvMood mood, Palette? palette, BitmapSource? art)
    {
        string colors = Cfg.Colors;
        if (colors == "art" && art != null)
        {
            if (!ReferenceEquals(art, _lastArt) || _artStops == null)
            {
                _lastArt = art;
                var p = Palette.FromArt(art);
                _artStops = new[] { p[0], p[2], p[4] };
            }
            return _artStops;
        }
        if (colors == "widget" && palette != null) return new[] { palette[0], palette[2], palette[4] };
        return mood.Stops;
    }

    /// <summary>Canción nueva: olvida casi todo lo anterior y vuelve a leer.</summary>
    private void SongChanged(VisualContext c)
    {
        string song = c.Media != null && c.Media.IsPlaying ? c.Media.Title + "\n" + c.Media.Artist : "";
        if (song == _lastSong) return;
        _lastSong = song;
        if (song.Length == 0) return;
        _beats.Clear();
        _heard = 0;
        _nextCheckAt = FirstReadMs;
        _pending = null;
    }

    public override void Update(VisualContext c)
    {
        double dtMs = Math.Clamp(c.Dt * 1000, 4, 100);
        _timeMs += dtMs;
        double step = dtMs / 16.667;
        var a = c.Audio;
        var cfg = Cfg;
        _ctxPalette = c.Palette;
        _ctxArt = c.Art;

        // Sin sonido, una respiración suave (como Weyv): el mundo no se congela.
        bool idle = a == null || !a.HasSignal;
        _idleMix += ((idle ? 1 : 0) - _idleMix) * (1 - Math.Pow(1 - 0.045, step));
        double live = 1 - _idleMix;
        for (int i = 0; i < EnvFrame.BandCount; i++)
        {
            double p = i / (double)(EnvFrame.BandCount - 1);
            double amb = 0.055 + 0.042 * Math.Sin(_timeMs * 0.0019 + p * 6.8) + 0.026 * Math.Sin(_timeMs * 0.0011 - p * 3.1);
            amb = Math.Max(0.015, amb * (1 - p * 0.45));
            double real = a != null && i < a.Bars.Length ? a.Bars[i] : 0;
            _f.Bands[i] = amb * _idleMix + real * live;
        }
        double level = (a?.Volume ?? 0) * live + 0.12 * _idleMix;
        _f.Level = level;
        _f.Bass = (a?.Bass ?? 0) * live + 0.1 * _idleMix;
        _f.Mid = (a?.Mid ?? 0) * live + 0.08 * _idleMix;
        _f.Treble = (a?.Treble ?? 0) * live + 0.06 * _idleMix;
        _f.Beat = (a?.BeatPulse ?? 0) * live;
        _f.Time = _timeMs;

        SongChanged(c);
        if (a != null) Listen(step, live, a, level);

        // Qué mundo toca.
        int mode = Math.Clamp(Mode, 0, Moods.Length);
        if (mode != 0)
        {
            GoTo(Moods[mode - 1]);
            if (mode != _lastMode) Report();
        }
        else if (Preview == 1)
            GoTo(Moods[(int)(_timeMs / 4000) % Moods.Length]);
        else if (Preview == 2)
            GoTo(LiveMood != null && LiveAuto ? LiveMood : Moods[(int)(_timeMs / 7000) % Moods.Length]);
        else
        {
            if (_lastMode != 0) { _nextCheckAt = _heard + 1500; Report(); }
            Consider(cfg);
        }
        _lastMode = mode;

        // Colores: si cambió la elección o el tema, se recalculan.
        if (cfg.Colors != _lastColors || !ReferenceEquals(c.Palette, _lastPalette) || (cfg.Colors == "art" && !ReferenceEquals(c.Art, _lastArt)))
        {
            _lastColors = cfg.Colors;
            _lastPalette = c.Palette;
            _theme = ThemeFor(_current, c.Palette, c.Art);
        }

        // Fuerza: cuánto empuja la música al mundo.
        double amount = Math.Clamp(cfg.Intensity, 0.4, 1.8);
        if (Math.Abs(amount - 1) > 0.001)
        {
            for (int i = 0; i < _f.Bands.Length; i++) _f.Bands[i] = Math.Min(1, _f.Bands[i] * amount);
            _f.Bass = Math.Min(1, _f.Bass * amount);
            _f.Mid = Math.Min(1, _f.Mid * amount);
            _f.Treble = Math.Min(1, _f.Treble * amount);
            _f.Level = Math.Min(1, _f.Level * amount);
            _f.Beat = Math.Min(1, _f.Beat * amount);
        }
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        dc.DrawRectangle(Brushes.Black, null, b);
        dc.PushClip(new RectangleGeometry(b));
        dc.PushTransform(new TranslateTransform(b.X, b.Y));
        _f.Width = b.Width;
        _f.Height = b.Height;

        _f.Stops = _theme;
        _scenes[_current.Scene].Draw(dc, _f);

        if (_fading != null)
        {
            double t = (_timeMs - _fadeStart) / FadeMs;
            if (t >= 1 || _fading.Scene == _current.Scene) _fading = null;
            else
            {
                // El mundo que se va sigue moviéndose mientras se desvanece, así nada se congela en el aire.
                dc.PushOpacity(1 - t * t * (3 - 2 * t));
                dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, b.Width, b.Height));
                _f.Stops = _fadingTheme;
                _scenes[_fading.Scene].Draw(dc, _f);
                dc.Pop();
            }
        }
        dc.Pop();
        dc.Pop();
    }
}
