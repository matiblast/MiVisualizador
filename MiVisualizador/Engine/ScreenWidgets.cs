using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>Base de los widgets que cubren el monitor entero, detrás de los iconos.</summary>
internal abstract class ScreenWidget : DesktopWidget
{
    public override string Group => "Pantalla completa";
    public override Size DefaultSize => new(1920, 1080);
}

/// <summary>Luz de colores alrededor de la pantalla que pulsa con la música.</summary>
internal sealed class ScreenGlowWidget : ScreenWidget
{
    private static readonly string[] ModeNames = { "Bordes", "Abajo", "Esquinas", "Barras en el borde" };

    public override string Id => "glow";
    public override string Name => "Brillo de pantalla";
    public override string Subtitle => "Luz en los bordes que late";
    public override string[] Modes => ModeNames;

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        var a = c.Audio;
        double t = (Math.Min(b.Width, b.Height) / 1080.0) * (24 + a.Bass * 90 + a.BeatPulse * 40);
        double alpha = Math.Clamp(0.2 + a.Volume * 0.6 + a.BeatPulse * 0.25, 0, 0.95);
        double shift = c.Time * 0.04;
        Color C(double o) => c.Palette.Sample(Wrap(shift + o));

        switch (Mode)
        {
            case 1:
                Edge(dc, new Rect(b.X, b.Bottom - t * 2, b.Width, t * 2), new Point(0, 1), new Point(0, 0), C(0), alpha);
                break;
            case 2:
                foreach (var (p, o) in new[] { (b.TopLeft, 0.0), (b.TopRight, 0.25), (b.BottomRight, 0.5), (b.BottomLeft, 0.75) })
                {
                    var g = new RadialGradientBrush(Palette.WithAlpha(C(o), alpha), Colors.Transparent);
                    g.Freeze();
                    dc.DrawEllipse(g, null, p, t * 6, t * 6);
                }
                break;
            case 3:
                Edge(dc, new Rect(b.X, b.Bottom - t, b.Width, t), new Point(0, 1), new Point(0, 0), C(0), alpha * 0.6);
                int n = AudioFrame.BarCount;
                double slot = b.Width / n;
                for (int i = 0; i < n; i++)
                {
                    double h = 3 + a.Bars[i] * t * 2.2;
                    dc.DrawRectangle(Paint.Brush(c.Palette.Sample((double)i / n), 0.85), null,
                        new Rect(b.X + i * slot + 1, b.Bottom - h, Math.Max(1, slot - 2), h));
                }
                break;
            default:
                Edge(dc, new Rect(b.X, b.Y, t, b.Height), new Point(0, 0), new Point(1, 0), C(0), alpha);
                Edge(dc, new Rect(b.X, b.Y, b.Width, t), new Point(0, 0), new Point(0, 1), C(0.25), alpha);
                Edge(dc, new Rect(b.Right - t, b.Y, t, b.Height), new Point(1, 0), new Point(0, 0), C(0.5), alpha);
                Edge(dc, new Rect(b.X, b.Bottom - t, b.Width, t), new Point(0, 1), new Point(0, 0), C(0.75), alpha);
                break;
        }
    }

    private static double Wrap(double v)
    {
        v %= 2;
        return v <= 1 ? v : 2 - v;
    }

    private static void Edge(DrawingContext dc, Rect r, Point from, Point to, Color col, double alpha)
    {
        var g = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(col, alpha), 0),
                new(Palette.WithAlpha(col, alpha * 0.35), 0.4),
                new(Palette.WithAlpha(col, 0), 1),
            }, from, to);
        g.Freeze();
        dc.DrawRectangle(g, null, r);
    }
}

/// <summary>La portada de la canción como fondo de pantalla.</summary>
internal sealed class AlbumBackdropWidget : ScreenWidget
{
    private static readonly string[] ModeNames = { "Difuminada", "Nítida", "Respira" };
    private Brush? _vignette;
    private Size _vigSize;

    public override string Id => "backdrop";
    public override string Name => "Fondo de portada";
    public override string Subtitle => "La portada cubre el escritorio";
    public override string[] Modes => ModeNames;

    /// <summary>Estirar una imagen diminuta con filtro lineal da un difuminado suave y barato.</summary>
    public static void DrawBlurred(DrawingContext dc, System.Windows.Media.Imaging.BitmapSource img, Rect r)
    {
        var brush = new ImageBrush(img) { Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.Linear);
        brush.Freeze();
        dc.DrawRectangle(brush, null, r);
    }

    /// <summary>La puso el motor: la portada en miniatura para difuminar.</summary>
    public static Func<System.Windows.Media.Imaging.BitmapSource?>? Tiny;

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        dc.DrawRectangle(Paint.Brush(Color.FromRgb(0x06, 0x06, 0x0A)), null, b);
        var img = Mode == 1 ? c.Art : (Tiny?.Invoke() ?? c.Art);
        if (img != null)
        {
            double scale = Mode == 2 ? 1.04 + c.Audio.Bass * 0.05 : 1.04;
            double side = Math.Max(b.Width, b.Height) * scale;
            var r = new Rect(b.X + (b.Width - side) / 2, b.Y + (b.Height - side) / 2, side, side);
            dc.PushClip(new RectangleGeometry(b));
            dc.PushOpacity(Mode == 1 ? 0.85 : 0.9);
            if (Mode != 1) DrawBlurred(dc, img, r);
            else dc.DrawImage(img, r);
            dc.Pop();
            dc.Pop();
        }
        else
        {
            var g = new RadialGradientBrush(Palette.WithAlpha(c.Palette[2], 0.55), Palette.WithAlpha(c.Palette[0], 0.08)) { RadiusX = 0.8, RadiusY = 0.8 };
            g.Freeze();
            dc.DrawRectangle(g, null, b);
        }
        if (_vignette == null || _vigSize != b.Size)
        {
            _vigSize = b.Size;
            _vignette = Paint.Freeze(new RadialGradientBrush(
                new GradientStopCollection { new(Color.FromArgb(0x10, 0, 0, 0), 0.3), new(Color.FromArgb(0xC0, 0, 0, 0), 1) })
            { RadiusX = 0.75, RadiusY = 0.75 });
        }
        dc.DrawRectangle(_vignette, null, b);
    }
}
