using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>
/// Paisaje synthwave: suelo de cuadrícula en perspectiva que avanza hacia ti, montañas de líneas que
/// salen del espectro, sol a franjas y bruma en el horizonte. Con <see cref="Effect.Covering"/> pinta además
/// un cielo opaco con estrellas y sustituye al fondo de pantalla.
/// Modos: 0 Malla, 1 Sólido, 2 Atardecer (los usa Entornos: no cambiar el orden).
/// </summary>
internal sealed class TerrainEffect : Effect
{
    private const int Rows = 30;
    private const int Cols = 64;
    private const int Stars = 260;

    private static readonly string[] ModeNames = { "Malla", "Sólido", "Atardecer" };

    // _rows[0] es la fila más cercana; la más lejana entra por el horizonte.
    private readonly double[][] _rows = new double[Rows][];
    private readonly Point[] _line = new Point[Cols + 2];
    private readonly Point[,] _proj = new Point[Rows, Cols];
    private readonly double[] _starX = new double[Stars], _starY = new double[Stars], _starS = new double[Stars], _starP = new double[Stars];
    private double _offset;
    private double _speed = 3;
    private bool _filled;
    private int _rowSeed;
    private Size _sunSize;
    private Geometry? _sunShape;

    public override bool FullBleed => true;
    public override string[] Modes => ModeNames;
    public override bool DrawsOwnSky => true;
    /// <summary>Altura de las montañas (1 = normal). Entornos la baja para que el horizonte quede casi plano.</summary>
    public double HeightScale { get; set; } = 1;

    public TerrainEffect()
    {
        for (int r = 0; r < Rows; r++) _rows[r] = new double[Cols];
        var rnd = new Random(1234);
        for (int i = 0; i < Stars; i++)
        {
            _starX[i] = rnd.NextDouble();
            _starY[i] = Math.Pow(rnd.NextDouble(), 1.4); // más estrellas arriba
            _starS[i] = 0.5 + Math.Pow(rnd.NextDouble(), 3) * 1.6;
            _starP[i] = rnd.NextDouble() * Math.PI * 2;
        }
    }

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        double target = 2.2 + a.Bass * 4.5 + a.BeatPulse * 2;
        _speed += (target - _speed) * (1 - Math.Exp(-c.Dt * 4));
        _offset += c.Dt * _speed;

        if (!_filled)
        {
            _filled = true;
            _offset = Rows; // llena todo el terreno la primera vez
        }

        while (_offset >= 1)
        {
            _offset -= 1;
            _rowSeed++;
            var recycled = _rows[0];
            Array.Copy(_rows, 1, _rows, 0, Rows - 1);
            for (int i = 0; i < Cols; i++)
            {
                double u = (double)i / (Cols - 1);
                double d = Math.Abs(u - 0.5) * 2;                    // 0 en el centro, 1 en los lados
                int idx = 4 + (int)(d * 100);
                double v = a.Fine[Math.Min(AudioFrame.FineCount - 1, idx)];
                double valley = Smooth((d - 0.16) / 0.55);            // camino plano en el centro
                double ridge = 0.10 * Math.Sin(i * 0.9 + _rowSeed * 0.35) + 0.07 * Math.Sin(i * 0.37 - _rowSeed * 0.21);
                recycled[i] = Math.Max(0, v * 1.2 + ridge + 0.12) * valley;
            }
            _rows[Rows - 1] = recycled;
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var a = c.Audio;
        double w = c.Width, h = c.Height;
        double horizon = h * (Covering ? 0.56 : 0.32);
        double depth = h - horizon;
        Color near = c.Palette[1], far = c.Palette[3], deep = Color.FromRgb(0x07, 0x05, 0x12);

        if (Covering) DrawSky(dc, c, w, h, horizon);
        if (Covering || Mode == 2) DrawSun(dc, c, w, horizon);

        // Bruma de color pegada al horizonte.
        var haze = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(far, 0), 0),
                new(Palette.WithAlpha(far, 0.30 + a.Bass * 0.2), 0.5),
                new(Palette.WithAlpha(far, 0), 1),
            }, new Point(0, 0), new Point(0, 1));
        haze.Freeze();
        dc.DrawRectangle(haze, null, new Rect(0, horizon - h * 0.07, w, h * 0.14));

        // Suelo opaco cuando cubre la pantalla.
        if (Covering)
        {
            var ground = new LinearGradientBrush(Color.FromRgb(0x10, 0x09, 0x22), deep, 90);
            ground.Freeze();
            dc.DrawRectangle(ground, null, new Rect(0, horizon, w, h - horizon));
        }

        // Proyección de la malla.
        for (int r = 0; r < Rows; r++)
        {
            double z = r + 1 - _offset;
            double scale = 1.0 / Math.Max(0.3, z);
            double baseY = horizon + depth * scale;
            // En Atardecer el suelo cercano es plano y las montañas quedan al fondo.
            double rowLift = Mode == 2 ? Smooth((r / (double)Rows - 0.45) / 0.4) : 1;
            for (int i = 0; i < Cols; i++)
            {
                double u = (double)i / (Cols - 1) - 0.5;
                double x = w / 2 + u * w * 5.5 * scale;
                // Las montañas lejanas no encogen tanto, para que se lean en el horizonte.
                double hs = Mode == 2 ? Math.Pow(scale, 0.45) * 0.9 : Math.Pow(scale, 0.75) * 0.6;
                double y = baseY - _rows[r][i] * h * 0.4 * HeightScale * rowLift * hs;
                _proj[r, i] = new Point(x, y);
            }
        }

        var groundFill = Covering ? Paint.Brush(deep) : SideFade(deep, 0.78);
        for (int r = Rows - 1; r >= 0; r--)
        {
            double z = r + 1 - _offset;
            double fade = Math.Clamp(1 - z / Rows, 0, 1);       // 1 cerca, 0 en el horizonte
            double scale = 1.0 / Math.Max(0.3, z);
            double baseY = horizon + depth * scale;

            for (int i = 0; i < Cols; i++) _line[i] = _proj[r, i];
            _line[Cols] = new Point(_proj[r, Cols - 1].X, baseY + 6);
            _line[Cols + 1] = new Point(_proj[r, 0].X, baseY + 6);
            var ridge = Paint.Poly(_line, Cols + 2, closed: true, filled: true);
            var crest = Paint.Poly(_line, Cols, false, false);
            Color col = Palette.Lerp(far, near, Math.Pow(fade, 0.8));

            dc.DrawGeometry(groundFill, null, ridge);
            if (Mode == 1)
            {
                // Sólido: relleno con degradado vertical y filo brillante.
                var solid = new LinearGradientBrush(Palette.WithAlpha(col, 0.18 + fade * 0.35), Palette.WithAlpha(deep, 0.0), 90);
                solid.Freeze();
                dc.DrawGeometry(solid, null, ridge);
            }

            double alpha = 0.25 + fade * 0.75;
            double thick = 0.8 + fade * 1.6;
            dc.DrawGeometry(null, FadePen(col, alpha * 0.18, thick * 4), crest);   // brillo
            dc.DrawGeometry(null, FadePen(Palette.Lerp(col, Colors.White, 0.25 * fade), alpha, thick), crest);

            // Líneas hacia el horizonte (la cuadrícula).
            if (r < Rows - 1 && Mode != 1)
            {
                var pen = Paint.Pen(col, alpha * 0.45, Math.Max(0.6, thick * 0.6));
                for (int i = 0; i < Cols; i += 3)
                    dc.DrawLine(pen, _proj[r, i], _proj[r + 1, i]);
            }
        }

        // Línea del horizonte con brillo.
        dc.DrawRectangle(Paint.Brush(far, 0.25), null, new Rect(0, horizon - 3, w, 6));
        dc.DrawRectangle(Paint.Brush(Palette.Lerp(far, Colors.White, 0.4), 0.9), null, new Rect(0, horizon - 0.75, w, 1.5));
    }

    // ---------------------------------------------------------------------------------------------

    private void DrawSky(DrawingContext dc, VisualContext c, double w, double h, double horizon)
    {
        var sky = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(0x03, 0x02, 0x0A), 0),
                new(Color.FromRgb(0x0B, 0x07, 0x22), 0.55),
                new(Palette.Lerp(Color.FromRgb(0x1A, 0x0C, 0x3A), c.Palette[2], 0.35), 0.86),
                new(Palette.Lerp(Color.FromRgb(0x30, 0x10, 0x48), c.Palette[3], 0.45), 1),
            }, new Point(0, 0), new Point(0, horizon / h)) { MappingMode = BrushMappingMode.RelativeToBoundingBox };
        sky.Freeze();
        dc.DrawRectangle(sky, null, new Rect(0, 0, w, horizon + 1));

        // Estrellas que titilan; las de abajo se apagan con la bruma.
        for (int i = 0; i < Stars; i++)
        {
            double y = _starY[i] * horizon * 0.95;
            double tw = 0.55 + 0.45 * Math.Sin(c.Time * (1.1 + _starS[i]) + _starP[i]);
            double fadeLow = 1 - Smooth((y / horizon - 0.6) / 0.4);
            double alpha = tw * fadeLow * (0.35 + _starS[i] * 0.35);
            if (alpha < 0.03) continue;
            var p = new Point(_starX[i] * w, y);
            double s = _starS[i] * (1 + c.Audio.Treble * 0.4);
            if (_starS[i] > 1.4) dc.DrawEllipse(Paint.Brush(Colors.White, alpha * 0.25), null, p, s * 3, s * 3);
            dc.DrawEllipse(Paint.Brush(Colors.White, alpha), null, p, s, s);
        }
    }

    private void DrawSun(DrawingContext dc, VisualContext c, double w, double horizon)
    {
        double r = Math.Min(w * 0.13, horizon * 0.8);
        if (r < 8) return;
        double pulse = 1 + c.Audio.Bass * 0.06 + c.Audio.BeatPulse * 0.03;
        var center = new Point(w / 2, horizon - r * 0.15);

        // Halo.
        var halo = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(c.Palette[3], 0.45), 0.35),
                new(Palette.WithAlpha(c.Palette[3], 0.12), 0.65),
                new(Colors.Transparent, 1),
            });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, r * 2.1 * pulse, r * 2.1 * pulse);

        // Disco con franjas recortadas (de verdad transparentes), más gruesas hacia abajo.
        var size = new Size(Math.Round(r), Math.Round(center.Y));
        if (_sunShape == null || _sunSize != size)
        {
            _sunSize = size;
            Geometry shape = new EllipseGeometry(center, r, r);
            // Franjas en la mitad baja de la parte visible (entre la mitad del sol y el horizonte).
            double top = center.Y - r * 0.15, span = horizon - top;
            for (int k = 0; k < 7; k++)
            {
                double y = top + span * (k / 7.0);
                double th = span * (0.03 + k * 0.012);
                shape = new CombinedGeometry(GeometryCombineMode.Exclude, shape, new RectangleGeometry(new Rect(center.X - r - 2, y, r * 2 + 4, th)));
            }
            var clip = new RectangleGeometry(new Rect(0, 0, w, horizon));
            shape = new CombinedGeometry(GeometryCombineMode.Intersect, shape, clip);
            shape.Freeze();
            _sunShape = shape;
        }
        var fill = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.Lerp(c.Palette[4], Colors.White, 0.25), 0),
                new(c.Palette[4], 0.35),
                new(c.Palette[3], 0.75),
                new(Palette.Lerp(c.Palette[3], c.Palette[2], 0.5), 1),
            }, new Point(0, 0), new Point(0, 1));
        fill.Freeze();
        dc.DrawGeometry(fill, null, _sunShape);
    }

    // ---------------------------------------------------------------------------------------------

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Pen FadePen(Color col, double alpha, double thickness)
    {
        var p = new Pen(SideFade(col, alpha), thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        p.Freeze();
        return p;
    }

    /// <summary>Color que se desvanece hacia los extremos izquierdo y derecho.</summary>
    private static Brush SideFade(Color col, double alpha)
    {
        var b = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(col, 0), 0),
                new(Palette.WithAlpha(col, alpha), 0.12),
                new(Palette.WithAlpha(col, alpha), 0.88),
                new(Palette.WithAlpha(col, 0), 1),
            }, new Point(0, 0.5), new Point(1, 0.5));
        b.Freeze();
        return b;
    }
}
