using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiVisualizador.Effects;

/// <summary>Gradiente de 5 colores que usan todos los efectos.</summary>
internal sealed class Palette
{
    public Color[] Stops { get; }

    public Palette(params Color[] stops) => Stops = stops;

    public static readonly Palette Aurora = new(
        Color.FromRgb(0x3D, 0xF5, 0xC8), // menta
        Color.FromRgb(0x3A, 0xA8, 0xFF), // azul cielo
        Color.FromRgb(0x8A, 0x5C, 0xFF), // violeta
        Color.FromRgb(0xFF, 0x5C, 0xA8), // rosa
        Color.FromRgb(0xFF, 0xB8, 0x5C)); // ámbar

    public Color this[int i] => Stops[Math.Clamp(i, 0, Stops.Length - 1)];

    // ------------------------------------------------------------------
    //  Temas
    // ------------------------------------------------------------------

    public sealed record Theme(string Id, string Name, Palette Palette);

    public static readonly IReadOnlyList<Theme> Themes = new List<Theme>
    {
        new("aurora", "Aurora", Aurora),
        new("nebula", "Nebulosa", new Palette(
            Color.FromRgb(0x6C, 0x5C, 0xFF), Color.FromRgb(0x9B, 0x4D, 0xFF), Color.FromRgb(0xC8, 0x4D, 0xF0),
            Color.FromRgb(0xF0, 0x5C, 0xC8), Color.FromRgb(0x5C, 0xC8, 0xFF))),
        new("sunset", "Atardecer", new Palette(
            Color.FromRgb(0xFF, 0xD1, 0x5C), Color.FromRgb(0xFF, 0x9A, 0x4D), Color.FromRgb(0xFF, 0x5C, 0x6C),
            Color.FromRgb(0xD9, 0x4D, 0xA8), Color.FromRgb(0x8A, 0x4D, 0xD9))),
        new("ocean", "Océano", new Palette(
            Color.FromRgb(0x5C, 0xFF, 0xE0), Color.FromRgb(0x3D, 0xD9, 0xF5), Color.FromRgb(0x3A, 0x9A, 0xFF),
            Color.FromRgb(0x3D, 0x5C, 0xF5), Color.FromRgb(0x7A, 0x5C, 0xFF))),
        new("forest", "Bosque", new Palette(
            Color.FromRgb(0xC8, 0xF5, 0x5C), Color.FromRgb(0x7A, 0xF0, 0x6C), Color.FromRgb(0x3D, 0xE0, 0x9A),
            Color.FromRgb(0x3D, 0xC8, 0xC8), Color.FromRgb(0x3D, 0x9A, 0xE0))),
        new("mono", "Blanco", new Palette(
            Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xE6, 0xE9, 0xF0), Color.FromRgb(0xC8, 0xCE, 0xDA),
            Color.FromRgb(0xE6, 0xE9, 0xF0), Color.FromRgb(0xFF, 0xFF, 0xFF))),
    };

    /// <summary>Un color elegido: gradiente de tres tonos que se abre hacia ambos lados del matiz.</summary>
    public static Palette FromHue(double hue)
    {
        Color a = FromHsv((hue + 320) % 360, 0.7, 1), b = FromHsv(hue % 360, 0.75, 1), c = FromHsv((hue + 40) % 360, 0.7, 1);
        return new Palette(a, Lerp(a, b, 0.5), b, Lerp(b, c, 0.5), c);
    }

    public static Palette ByTheme(string? id, double customHue)
    {
        if (id == "custom") return FromHue(customHue);
        foreach (var t in Themes)
            if (t.Id == id) return t.Palette;
        return Aurora;
    }

    /// <summary>Color en la posición t (0..1) del gradiente.</summary>
    public Color Sample(double t)
    {
        t = Math.Clamp(t, 0, 1) * (Stops.Length - 1);
        int i = Math.Min((int)t, Stops.Length - 2);
        return Lerp(Stops[i], Stops[i + 1], t - i);
    }

    public GradientStopCollection ToGradient(double alpha = 1)
    {
        var g = new GradientStopCollection();
        for (int i = 0; i < Stops.Length; i++)
            g.Add(new GradientStop(WithAlpha(Stops[i], alpha), (double)i / (Stops.Length - 1)));
        g.Freeze();
        return g;
    }

    public static Color Lerp(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (byte)(a.A + (b.A - a.A) * t),
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    public static Color WithAlpha(Color c, double a) =>
        Color.FromArgb((byte)(Math.Clamp(a, 0, 1) * 255), c.R, c.G, c.B);

    // ------------------------------------------------------------------
    //  Mood sync: los 3 colores principales de la portada
    // ------------------------------------------------------------------

    public static Palette FromArt(BitmapSource? art)
    {
        if (art == null) return Aurora;
        try
        {
            var colors = Dominant(art, 3);
            if (colors.Count == 0) return Aurora;
            while (colors.Count < 3)
                colors.Add(RotateHue(colors[0], colors.Count == 1 ? 40 : -40));

            var c = colors.Select(Vivid).ToArray();
            return new Palette(c[0], Lerp(c[0], c[1], 0.5), c[1], Lerp(c[1], c[2], 0.5), c[2]);
        }
        catch
        {
            return Aurora;
        }
    }

    private static List<Color> Dominant(BitmapSource src, int count)
    {
        const int size = 48;
        BitmapSource small = new TransformedBitmap(src,
            new ScaleTransform((double)size / src.PixelWidth, (double)size / src.PixelHeight));
        var bgra = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
        int w = bgra.PixelWidth, h = bgra.PixelHeight, stride = w * 4;
        var px = new byte[stride * h];
        bgra.CopyPixels(px, stride, 0);

        const int buckets = 24; // 15° de tono cada uno
        var weight = new double[buckets];
        var sumR = new double[buckets];
        var sumG = new double[buckets];
        var sumB = new double[buckets];

        for (int i = 0; i < px.Length; i += 4)
        {
            double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0;
            ToHsv(r, g, b, out double hue, out double sat, out double val);
            if (val < 0.15 || sat < 0.18) continue; // ignora negros y grises
            int k = (int)(hue / 360 * buckets) % buckets;
            double wgt = sat * val;
            weight[k] += wgt;
            sumR[k] += r * wgt;
            sumG[k] += g * wgt;
            sumB[k] += b * wgt;
        }

        var order = Enumerable.Range(0, buckets).Where(k => weight[k] > 0.5)
            .OrderByDescending(k => weight[k]).ToList();
        var chosen = new List<int>();
        foreach (int k in order)
        {
            if (chosen.All(c => Math.Min(Math.Abs(c - k), buckets - Math.Abs(c - k)) >= 2))
                chosen.Add(k);
            if (chosen.Count == count) break;
        }

        return chosen.Select(k => Color.FromRgb(
            (byte)(sumR[k] / weight[k] * 255),
            (byte)(sumG[k] / weight[k] * 255),
            (byte)(sumB[k] / weight[k] * 255))).ToList();
    }

    /// <summary>Sube saturación y brillo para que el color luzca sobre el fondo.</summary>
    private static Color Vivid(Color c)
    {
        ToHsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out double h, out double s, out double v);
        return FromHsv(h, Math.Max(s, 0.55), Math.Max(v, 0.88));
    }

    private static Color RotateHue(Color c, double degrees)
    {
        ToHsv(c.R / 255.0, c.G / 255.0, c.B / 255.0, out double h, out double s, out double v);
        return FromHsv((h + degrees + 360) % 360, s, v);
    }

    private static void ToHsv(double r, double g, double b, out double h, out double s, out double v)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        v = max;
        s = max <= 0 ? 0 : d / max;
        if (d <= 1e-9) h = 0;
        else if (max == r) h = 60 * (((g - b) / d + 6) % 6);
        else if (max == g) h = 60 * ((b - r) / d + 2);
        else h = 60 * ((r - g) / d + 4);
    }

    public static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = (h % 360) switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}
