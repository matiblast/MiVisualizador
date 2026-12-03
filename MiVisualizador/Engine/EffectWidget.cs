using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>Convierte un efecto en un widget del escritorio, con su difuminado de bordes.</summary>
internal sealed class EffectWidget : DesktopWidget
{
    private static readonly HashSet<string> MusicObjects = new() { "vinyl", "cassette", "cd", "neon" };
    private static readonly Dictionary<string, string> Subtitles = new()
    {
        ["bars"] = "Barras que suben con cada frecuencia",
        ["orb"] = "Una esfera que late con los bajos",
        ["vinyl"] = "Gira al ritmo de la canción",
        ["waterfall"] = "La música como una cascada",
        ["scope"] = "La onda en vivo",
        ["particles"] = "Chispas en cada golpe",
        ["terrain"] = "Montañas que avanzan hacia ti",
        ["meters"] = "Agujas de equipo de audio",
        ["starfield"] = "Viaje entre estrellas",
        ["hex"] = "Panal que se enciende",
        ["glitch"] = "La canción se rompe en los picos",
        ["constellations"] = "Estrellas que se unen",
        ["cassette"] = "Las ruedas giran con el volumen",
        ["cd"] = "Portada impresa y reflejo arcoíris",
        ["neon"] = "El título en un letrero",
        ["fluid"] = "Humo que la música agita",
    };

    private readonly EffectCatalog.Entry _entry;
    private readonly Effect _effect;
    private Brush? _maskH, _maskV;
    private Size _maskSize;
    private EdgeFade _maskFade;

    public EffectWidget(EffectCatalog.Entry entry)
    {
        _entry = entry;
        _effect = entry.Create();
    }

    public override string Id => _entry.Id;
    public override string Name => _entry.Name;
    public override string Group => MusicObjects.Contains(_entry.Id) ? "Objetos musicales" : "Visualizadores";
    public override string Subtitle => Subtitles.TryGetValue(_entry.Id, out var s) ? s : "";
    public override string[] Modes => _effect.Modes;

    public override Size DefaultSize => _entry.Id switch
    {
        "bars" or "waterfall" or "scope" or "terrain" or "hex" => new Size(900, 240),
        "orb" or "particles" or "starfield" or "constellations" or "fluid" => new Size(560, 320),
        "meters" => new Size(620, 220),
        "neon" => new Size(1300, 240),
        "cd" => new Size(440, 420),
        "vinyl" => new Size(460, 400),
        "glitch" => new Size(760, 220),
        _ => new Size(640, 280),
    };

    /// <summary>"Cubrir toda la pantalla": el efecto ocupa el monitor con un cielo opaco y tapa el fondo.</summary>
    public bool Cover { get; set; }
    public bool CanCover => Group == "Visualizadores";

    private readonly double[] _starX = new double[180], _starY = new double[180], _starP = new double[180];
    private bool _starsReady;
    private Brush? _sky;
    private double _skyH;

    public override void Update(VisualContext c)
    {
        _effect.Mode = Mode;
        _effect.Covering = Cover && CanCover;
        _effect.Update(c);
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect bounds)
    {
        _effect.Mode = Mode;
        bool cover = Cover && CanCover;
        _effect.Covering = cover;
        c.Width = bounds.Width;
        c.Height = bounds.Height;
        if (bounds.Width < 8 || bounds.Height < 8) return;

        dc.PushTransform(new TranslateTransform(bounds.X, bounds.Y));
        if (cover && !_effect.DrawsOwnSky) DrawSky(dc, c, bounds.Size);
        var fade = cover ? EdgeFade.None : _effect.Fade;
        bool masked = fade != EdgeFade.None;
        if (masked)
        {
            EnsureMasks(bounds.Size, fade);
            dc.PushOpacityMask(_maskV);
            dc.PushOpacityMask(_maskH);
        }
        try { _effect.Render(dc, c); } catch { }
        if (masked)
        {
            dc.Pop();
            dc.Pop();
        }
        dc.Pop();
    }

    /// <summary>Cielo opaco genérico (negro azulado con estrellas que titilan) para cubrir el fondo de pantalla.</summary>
    private void DrawSky(DrawingContext dc, VisualContext c, Size s)
    {
        if (_sky == null || Math.Abs(_skyH - s.Height) > 1)
        {
            _skyH = s.Height;
            var g = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0x02, 0x02, 0x07), 0),
                    new(Color.FromRgb(0x08, 0x06, 0x16), 0.6),
                    new(Color.FromRgb(0x0E, 0x08, 0x20), 1),
                }, new Point(0, 0), new Point(0, s.Height)) { MappingMode = BrushMappingMode.Absolute };
            g.Freeze();
            _sky = g;
        }
        dc.DrawRectangle(_sky, null, new Rect(s));
        if (!_starsReady)
        {
            var r = new Random(11);
            for (int i = 0; i < _starX.Length; i++) { _starX[i] = r.NextDouble(); _starY[i] = r.NextDouble() * 0.7; _starP[i] = r.NextDouble() * 6; }
            _starsReady = true;
        }
        for (int i = 0; i < _starX.Length; i++)
        {
            double tw = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(c.Time * 1.2 + _starP[i]));
            double rr = 0.6 + (i % 6 == 0 ? 0.7 : 0);
            dc.DrawEllipse(Paint.Brush(Colors.White, tw * 0.75), null, new Point(_starX[i] * s.Width, _starY[i] * s.Height), rr, rr);
        }
    }

    private void EnsureMasks(Size s, EdgeFade fade)
    {
        if (_maskH != null && s == _maskSize && fade == _maskFade) return;
        _maskSize = s;
        _maskFade = fade;
        (double top, double bottom, double side) = fade == EdgeFade.Bars ? (0.16, 0.0, 0.06) : (0.07, 0.07, 0.06);
        _maskV = Mask(new Point(0, 0), new Point(0, s.Height), top, bottom);
        _maskH = Mask(new Point(0, 0), new Point(s.Width, 0), side, side);
    }

    private static Brush Mask(Point a, Point b, double start, double end)
    {
        var stops = new GradientStopCollection
        {
            new(start > 0 ? Colors.Transparent : Colors.Black, 0),
            new(Colors.Black, Math.Max(0.001, start)),
            new(Colors.Black, Math.Min(0.999, 1 - end)),
            new(end > 0 ? Colors.Transparent : Colors.Black, 1),
        };
        var brush = new LinearGradientBrush(stops, a, b) { MappingMode = BrushMappingMode.Absolute };
        brush.Freeze();
        return brush;
    }
}

/// <summary>Todos los widgets que se pueden poner en el escritorio.</summary>
internal static class WidgetRegistry
{
    public sealed record Entry(string Id, string Name, string Group, string Subtitle, string[] Modes, Func<DesktopWidget> Create);

    public static readonly string[] GroupOrder = { "Visualizadores", "Objetos musicales", "Pantalla completa", "Texto e info" };

    public static readonly Dictionary<string, string> GroupNotes = new()
    {
        ["Visualizadores"] = "Formas que se mueven con lo que suena",
        ["Objetos musicales"] = "Discos, casetes y letreros que siguen la canción",
        ["Pantalla completa"] = "Detrás de tus iconos o alrededor de tus ventanas",
        ["Texto e info"] = "Hora, canción, calendario y tu PC",
    };

    private static List<Entry>? _all;

    public static IReadOnlyList<Entry> All => _all ??= Build();

    public static Entry? Find(string id) => All.FirstOrDefault(e => e.Id == id);

    private static List<Entry> Build()
    {
        var list = new List<Entry>();
        foreach (var e in EffectCatalog.All)
        {
            var entry = e;
            Add(list, () => new EffectWidget(entry));
        }
        Add(list, () => new EnvironmentWidget());
        Add(list, () => new ScreenGlowWidget());
        Add(list, () => new AlbumBackdropWidget());

        // Texto e información (Widgets\WidgetCatalog).
        foreach (var (_, create) in WidgetCatalog.All)
            Add(list, create);
        return list;
    }

    private static void Add(List<Entry> list, Func<DesktopWidget> create)
    {
        try
        {
            var w = create();
            if (list.Any(x => x.Id == w.Id)) return;
            list.Add(new Entry(w.Id, w.Name, w.Group, w.Subtitle, w.Modes, create));
        }
        catch
        {
            // Un widget roto no debe impedir que arranque la app.
        }
    }
}
