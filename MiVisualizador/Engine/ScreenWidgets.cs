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

/// <summary>Paisajes animados: cielo con estrellas y cuadrícula synthwave que avanza con el bajo.</summary>
internal sealed class EnvironmentWidget : ScreenWidget
{
    private static readonly string[] ModeNames = { "Rejilla", "Atardecer", "Espacio", "Montañas" };
    /// <summary>Líneas azul-violeta finas de la rejilla, sin depender del tema.</summary>
    private static readonly Palette GridColors = new(
        Color.FromRgb(0x6C, 0x7C, 0xFF), Color.FromRgb(0x7A, 0x70, 0xFF), Color.FromRgb(0x8A, 0x66, 0xFF),
        Color.FromRgb(0x9A, 0x60, 0xF0), Color.FromRgb(0x6C, 0x8C, 0xFF));
    private readonly TerrainEffect _terrain = new();
    private readonly StarfieldEffect _stars = new();
    private readonly VisualContext _sub = new();
    private Brush? _sky;
    private double _skyH;
    private readonly double[] _sx = new double[160], _sy = new double[160], _sp = new double[160];
    private bool _ready;

    public override string Id => "environments";
    public override string Name => "Entornos";
    public override string Subtitle => "Un paisaje que conduce con la música";
    public override string[] Modes => ModeNames;

    public override void Update(VisualContext c)
    {
        if (!_ready)
        {
            var r = new Random(7);
            for (int i = 0; i < _sx.Length; i++) { _sx[i] = r.NextDouble(); _sy[i] = r.NextDouble() * 0.55; _sp[i] = r.NextDouble() * 6; }
            _ready = true;
        }
        Copy(c);
        if (Mode == 2)
        {
            _sub.Width = c.Width; _sub.Height = c.Height;
            _stars.Mode = 1;
            _stars.Update(_sub);
        }
        else
        {
            _sub.Width = c.Width; _sub.Height = c.Height * 0.62;
            if (Mode == 0)
            {
                // La rejilla avanza hacia ti; más rápido con el bajo.
                _gridOffset = (_gridOffset + c.Dt * (0.25 + c.Audio.Bass * 1.4 + c.Audio.BeatPulse * 0.6)) % 1;
                double u = c.Dt * 10;
                for (int i = 0; i < _ridge.Length; i++)
                {
                    double d = Math.Abs(i / (double)(_ridge.Length - 1) - 0.5) * 2;
                    double v = c.Audio.Fine[Math.Min(AudioFrame.FineCount - 1, 4 + (int)(d * 100))] * Math.Pow(d, 0.8);
                    _ridge[i] += (v - _ridge[i]) * Math.Min(1, u);
                }
                return;
            }
            _terrain.Mode = Mode switch { 1 => 2, 3 => 1, _ => 0 };
            _terrain.Update(_sub);
        }
    }

    private double _gridOffset;
    private readonly double[] _ridge = new double[90];
    private readonly Point[] _ridgePts = new Point[92];

    /// <summary>Cuadrícula plana en perspectiva, de líneas finas azul-violeta, con montañas bajas en el horizonte.</summary>
    private void DrawGrid(DrawingContext dc, VisualContext c, Rect b)
    {
        double horizon = b.Y + b.Height * 0.574;
        double cx = b.X + b.Width / 2;
        double depth = b.Bottom - horizon;
        Color line = GridColors[1];

        // Brillo suave a lo largo del horizonte.
        var glow = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Colors.Transparent, 0),
                new(Palette.WithAlpha(GridColors[2], 0.22 + c.Audio.Bass * 0.15), 0.5),
                new(Colors.Transparent, 1),
            }, new Point(0, horizon - b.Height * 0.12), new Point(0, horizon + b.Height * 0.12)) { MappingMode = BrushMappingMode.Absolute };
        glow.Freeze();
        dc.DrawRectangle(glow, null, new Rect(b.X, horizon - b.Height * 0.12, b.Width, b.Height * 0.24));

        // Montañas de líneas muy bajas sobre el horizonte.
        int n = _ridge.Length;
        for (int i = 0; i < n; i++)
            _ridgePts[i] = new Point(b.X + b.Width * i / (n - 1), horizon - (0.15 + _ridge[i]) * b.Height * 0.06);
        _ridgePts[n] = new Point(b.Right, horizon);
        _ridgePts[n + 1] = new Point(b.X, horizon);
        dc.DrawGeometry(Paint.Brush(Color.FromRgb(0x06, 0x05, 0x10), 0.95), Paint.Pen(line, 0.55, 1.2), Paint.Poly(_ridgePts, n + 2, true, true));

        // Líneas horizontales: más juntas cerca del horizonte, avanzan hacia ti.
        for (int k = 0; k < 26; k++)
        {
            double z = (k + 1 - _gridOffset) / 26.0;          // 0 = horizonte, 1 = abajo del todo
            if (z <= 0) continue;
            double y = horizon + depth * Math.Pow(z, 2.6);
            double a = 0.12 + 0.55 * z;
            dc.DrawLine(Paint.Pen(line, a, 0.8 + z * 0.7), new Point(b.X, y), new Point(b.Right, y));
        }
        // Líneas que se juntan en el punto de fuga.
        for (int k = -24; k <= 24; k++)
        {
            double xb = cx + k * b.Width * 0.09;
            double a = 0.5 - Math.Abs(k) * 0.012;
            dc.DrawLine(Paint.Pen(line, Math.Max(0.12, a), 0.9), new Point(cx + k * b.Width * 0.004, horizon), new Point(xb, b.Bottom));
        }
        dc.DrawLine(Paint.Pen(GridColors[2], 0.75, 1.2), new Point(b.X, horizon), new Point(b.Right, horizon));
    }

    private void Copy(VisualContext c)
    {
        _sub.Audio = c.Audio; _sub.Palette = c.Palette; _sub.Media = c.Media; _sub.Art = c.Art;
        _sub.Dt = c.Dt; _sub.Time = c.Time; _sub.PixelsPerDip = c.PixelsPerDip;
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        Copy(c);
        if (_sky == null || Math.Abs(_skyH - b.Height) > 1)
        {
            _skyH = b.Height;
            _sky = Paint.Freeze(new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0x02, 0x02, 0x06), 0),
                    new(Color.FromRgb(0x07, 0x05, 0x14), 0.45),
                    new(Color.FromRgb(0x10, 0x08, 0x24), 0.62),
                    new(Color.FromRgb(0x05, 0x04, 0x0C), 1),
                }, new Point(0, b.Top), new Point(0, b.Bottom)) { MappingMode = BrushMappingMode.Absolute });
        }
        dc.DrawRectangle(_sky, null, b);

        // Estrellas quietas que titilan.
        for (int i = 0; i < _sx.Length; i++)
        {
            double tw = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(c.Time * 1.3 + _sp[i]));
            double r = 0.6 + (i % 5 == 0 ? 0.8 : 0) + c.Audio.Treble * 0.6;
            dc.DrawEllipse(Paint.Brush(Colors.White, tw * 0.8), null, new Point(b.X + _sx[i] * b.Width, b.Y + _sy[i] * b.Height), r, r);
        }

        if (Mode == 2)
        {
            _sub.Width = b.Width; _sub.Height = b.Height;
            dc.PushTransform(new TranslateTransform(b.X, b.Y));
            _stars.Render(dc, _sub);
            dc.Pop();
            return;
        }

        if (Mode == 0)
        {
            DrawGrid(dc, c, b);
            return;
        }

        double top = b.Height * 0.38;
        _sub.Width = b.Width; _sub.Height = b.Height - top;
        dc.PushTransform(new TranslateTransform(b.X, b.Y + top));
        _terrain.Render(dc, _sub);
        dc.Pop();
    }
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
