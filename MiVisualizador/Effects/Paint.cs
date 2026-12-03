using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>
/// Pinceles y lápices congelados y reutilizados, para no crear miles de objetos por segundo.
/// Los colores se redondean un poco para que la caché no crezca sin límite.
/// </summary>
internal static class Paint
{
    private static readonly Dictionary<uint, SolidColorBrush> Brushes = new();
    private static readonly Dictionary<ulong, Pen> Pens = new();

    private static uint Key(Color c) =>
        (uint)((c.A & 0xF8) << 24 | (c.R & 0xFC) << 16 | (c.G & 0xFC) << 8 | (c.B & 0xFC));

    public static Brush Brush(Color c, double alpha = 1)
    {
        if (alpha < 1) c = Palette.WithAlpha(c, c.A / 255.0 * alpha);
        uint k = Key(c);
        if (!Brushes.TryGetValue(k, out var b))
        {
            if (Brushes.Count > 4000) Brushes.Clear();
            b = new SolidColorBrush(c);
            b.Freeze();
            Brushes[k] = b;
        }
        return b;
    }

    public static Pen Pen(Color c, double alpha, double thickness)
    {
        if (alpha < 1) c = Palette.WithAlpha(c, c.A / 255.0 * alpha);
        int t = (int)Math.Round(Math.Clamp(thickness, 0.25, 200) * 4);
        ulong k = (ulong)Key(c) << 16 | (uint)t;
        if (!Pens.TryGetValue(k, out var p))
        {
            if (Pens.Count > 4000) Pens.Clear();
            p = new Pen(Brush(c), t / 4.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round,
            };
            p.Freeze();
            Pens[k] = p;
        }
        return p;
    }

    public static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    public static FormattedText Text(string s, double size, Brush brush, double pixelsPerDip,
        FontWeight? weight = null, string family = "Segoe UI", double maxWidth = 0)
    {
        var ft = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(family), FontStyles.Normal, weight ?? FontWeights.Normal, FontStretches.Normal),
            Math.Max(1, size), brush, pixelsPerDip);
        if (maxWidth > 1)
        {
            ft.MaxTextWidth = maxWidth;
            ft.MaxLineCount = 1;
            ft.Trimming = TextTrimming.CharacterEllipsis;
        }
        return ft;
    }

    /// <summary>Línea poligonal (o polígono cerrado/relleno) como geometría congelada.</summary>
    public static StreamGeometry Poly(IList<Point> pts, int count, bool closed, bool filled)
    {
        var g = new StreamGeometry();
        if (count < 2) return g;
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(pts[0], filled, closed);
            for (int i = 1; i < count; i++) ctx.LineTo(pts[i], true, true);
        }
        g.Freeze();
        return g;
    }
}
