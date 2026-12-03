using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador;

/// <summary>Superficie donde dibuja el efecto activo.</summary>
internal sealed class EffectView : FrameworkElement
{
    public VisualContext? Context { get; set; }
    public Effect? ActiveEffect { get; set; }

    public EffectView()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var c = Context;
        var e = ActiveEffect;
        if (c == null || e == null || ActualWidth < 8 || ActualHeight < 8) return;
        c.Width = ActualWidth;
        c.Height = ActualHeight;
        try
        {
            e.Render(dc, c);
        }
        catch
        {
            // Un fallo de dibujo no debe tumbar la app.
        }
    }
}

/// <summary>Luz de colores en los bordes que pulsa con la música.</summary>
internal sealed class EdgeGlowView : FrameworkElement
{
    public VisualContext? Context { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        var c = Context;
        double w = ActualWidth, h = ActualHeight;
        if (c == null || w < 8 || h < 8) return;
        var a = c.Audio;

        double t = 18 + a.Bass * 70 + a.BeatPulse * 35;
        double alpha = Math.Clamp(0.18 + a.Volume * 0.6 + a.BeatPulse * 0.25, 0, 0.95);
        double shift = c.Time * 0.04;

        Edge(dc, new Rect(0, 0, t, h), new Point(0, 0), new Point(1, 0), c.Palette.Sample(Wrap(shift)), alpha);
        Edge(dc, new Rect(0, 0, w, t), new Point(0, 0), new Point(0, 1), c.Palette.Sample(Wrap(shift + 0.25)), alpha);
        Edge(dc, new Rect(w - t, 0, t, h), new Point(1, 0), new Point(0, 0), c.Palette.Sample(Wrap(shift + 0.5)), alpha);
        Edge(dc, new Rect(0, h - t, w, t), new Point(0, 1), new Point(0, 0), c.Palette.Sample(Wrap(shift + 0.75)), alpha);
    }

    private static double Wrap(double v)
    {
        // Ida y vuelta por la paleta para que no haya saltos de color.
        v %= 2;
        return v <= 1 ? v : 2 - v;
    }

    private static void Edge(DrawingContext dc, Rect r, Point from, Point to, Color col, double alpha)
    {
        var b = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(col, alpha), 0),
                new(Palette.WithAlpha(col, alpha * 0.35), 0.4),
                new(Palette.WithAlpha(col, 0), 1),
            }, from, to);
        b.Freeze();
        dc.DrawRectangle(b, null, r);
    }
}
