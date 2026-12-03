using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiVisualizador.Effects;

/// <summary>Cómo se difuminan los bordes del área del efecto.</summary>
internal enum EdgeFade
{
    None,
    Soft,   // un poco en los cuatro lados
    Bars,   // arriba y a los lados
}

/// <summary>Lo que cada efecto recibe en cada fotograma.</summary>
internal sealed class VisualContext
{
    public AudioFrame Audio = null!;
    public Palette Palette = Palette.Aurora;
    public MediaSnapshot? Media;
    public BitmapSource? Art;
    public double Width;
    public double Height;
    public double Dt;
    public double Time;
    public double PixelsPerDip = 1;
    public readonly Random Rng = new();

    public string Title => string.IsNullOrWhiteSpace(Media?.Title) ? "MiVisualizador" : Media!.Title;
    public string Artist => Media?.Artist ?? "";
    public double Rand(double min, double max) => min + Rng.NextDouble() * (max - min);
}

internal abstract class Effect
{
    private static readonly string[] SingleMode = { "Normal" };

    /// <summary>Variantes del estilo que se eligen en el panel.</summary>
    public virtual string[] Modes => SingleMode;
    private int _mode;
    public int Mode
    {
        get => _mode;
        set => _mode = Math.Clamp(value, 0, Modes.Length - 1);
    }

    /// <summary>El efecto dibuja él mismo la portada o el título (se oculta el panel lateral).</summary>
    public virtual bool ShowsMediaInfo => false;
    /// <summary>Ocupa todo el ancho, también detrás del panel de la canción.</summary>
    public virtual bool FullBleed => false;
    public virtual EdgeFade Fade => EdgeFade.Soft;

    /// <summary>
    /// Lo pone el motor cuando el widget tiene "Cubrir toda la pantalla": el efecto ocupa el monitor
    /// y debe pintar un cielo opaco propio (si no lo hace, el motor pinta uno oscuro genérico).
    /// </summary>
    public bool Covering { get; set; }
    /// <summary>true si el efecto pinta él mismo el cielo cuando <see cref="Covering"/> está activo.</summary>
    public virtual bool DrawsOwnSky => false;

    public virtual void Update(VisualContext c) { }
    public abstract void Render(DrawingContext dc, VisualContext c);

    // ---- Ayudas comunes ----

    protected static void DrawArtCircle(DrawingContext dc, VisualContext c, Point center, double radius)
    {
        var clip = new EllipseGeometry(center, radius, radius);
        dc.PushClip(clip);
        if (c.Art != null)
        {
            dc.DrawImage(c.Art, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
        }
        else
        {
            var g = new RadialGradientBrush(c.Palette[0], c.Palette[3]);
            g.Freeze();
            dc.DrawRectangle(g, null, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
        }
        dc.Pop();
    }

    protected static void DrawSongText(DrawingContext dc, VisualContext c, double x, double centerY, double maxWidth,
        double titleSize = 22)
    {
        if (maxWidth < 60) return;
        var title = Paint.Text(c.Title, titleSize, Paint.Brush(Colors.White), c.PixelsPerDip,
            FontWeights.SemiBold, maxWidth: maxWidth);
        var artist = Paint.Text(c.Artist, titleSize * 0.7, Paint.Brush(Colors.White, 0.75), c.PixelsPerDip,
            maxWidth: maxWidth);
        double total = title.Height + (c.Artist.Length > 0 ? artist.Height + 4 : 0);
        double y = centerY - total / 2;
        // Sombra suave para leerse sobre cualquier fondo.
        var shadow = Paint.Text(c.Title, titleSize, Paint.Brush(Colors.Black, 0.55), c.PixelsPerDip,
            FontWeights.SemiBold, maxWidth: maxWidth);
        dc.DrawText(shadow, new Point(x + 1.5, y + 1.5));
        dc.DrawText(title, new Point(x, y));
        if (c.Artist.Length > 0) dc.DrawText(artist, new Point(x, y + title.Height + 4));
    }
}

/// <summary>Lista de efectos disponibles.</summary>
internal static class EffectCatalog
{
    public sealed record Entry(string Id, string Name, Func<Effect> Create)
    {
        private string[]? _modes;
        public string[] Modes => _modes ??= Create().Modes;
    }

    public static readonly IReadOnlyList<Entry> All = new List<Entry>
    {
        new("bars", "Barras", () => new BarsEffect()),
        new("orb", "Orb", () => new OrbEffect()),
        new("vinyl", "Vinyl", () => new VinylEffect()),
        new("waterfall", "Waterfall", () => new WaterfallEffect()),
        new("scope", "Scope", () => new ScopeEffect()),
        new("particles", "Particles", () => new ParticlesEffect()),
        new("terrain", "Terrain", () => new TerrainEffect()),
        new("meters", "Meters", () => new MetersEffect()),
        new("starfield", "Starfield", () => new StarfieldEffect()),
        new("hex", "Hex pulse", () => new HexPulseEffect()),
        new("glitch", "Glitch box", () => new GlitchBoxEffect()),
        new("constellations", "Constelaciones", () => new ConstellationsEffect()),
        new("cassette", "Casete", () => new CassetteEffect()),
        new("cd", "CD", () => new CdEffect()),
        new("neon", "Neón", () => new NeonEffect()),
        new("fluid", "Fluid", () => new FluidEffect()),
    };

    public static Entry Find(string? id)
    {
        foreach (var e in All)
            if (e.Id == id) return e;
        return All[0];
    }

    public static int IndexOf(string? id)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Id == id) return i;
        return 0;
    }
}
