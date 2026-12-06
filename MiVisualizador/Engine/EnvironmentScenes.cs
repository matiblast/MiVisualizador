using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador;

/// <summary>Lo que recibe cada mundo de Entornos en un fotograma (tiempo en milisegundos, como Weyv).</summary>
internal sealed class EnvFrame
{
    public const int BandCount = 72;
    public readonly double[] Bands = new double[BandCount];
    public double Level, Bass, Mid, Treble, Beat;
    public double Time;          // ms
    public double Width, Height;
    public Color[] Stops = { Colors.White, Colors.White, Colors.White };
}

/// <summary>Ayudas de dibujo compartidas por los mundos.</summary>
internal static class EnvDraw
{
    public static readonly Random Rng = new();
    public static double R() => Rng.NextDouble();

    /// <summary>Los tres colores del tema como una rampa continua.</summary>
    public static Color Mix(Color[] s, double t)
    {
        t = Math.Clamp(t, 0, 1) * (s.Length - 1);
        int i = Math.Min(s.Length - 2, (int)Math.Floor(t));
        double l = t - i;
        Color a = s[i], b = s[i + 1];
        return Color.FromRgb((byte)Math.Round(a.R + (b.R - a.R) * l), (byte)Math.Round(a.G + (b.G - a.G) * l), (byte)Math.Round(a.B + (b.B - a.B) * l));
    }

    public static Color Whiten(Color c, double k) =>
        Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));

    public static double PingPong(double t)
    {
        double x = ((t % 2) + 2) % 2;
        return x > 1 ? 2 - x : x;
    }

    public static int Population(double w, double h, double perPixel, int min, int max) =>
        (int)Math.Round(Math.Max(min, Math.Min(max, w * h / perPixel)));

    public static double Energy(double[] bands, double from, double to)
    {
        int a = (int)Math.Floor(from * bands.Length);
        int b = Math.Max(a + 1, (int)Math.Floor(to * bands.Length));
        double sum = 0;
        for (int i = a; i < b && i < bands.Length; i++) sum += bands[i];
        return sum / (b - a);
    }

    /// <summary>Espectro reflejado: graves en el centro, agudos a los dos lados.</summary>
    public static double Mirrored(double[] bands, double t)
    {
        double p = Math.Abs(t * 2 - 1);
        return bands[Math.Min(bands.Length - 1, (int)Math.Floor(p * (bands.Length - 1)))];
    }

    private static readonly Dictionary<uint, Brush> Sprites = new();

    /// <summary>Un resplandor redondo y suave de un color (el "sprite" de Weyv).</summary>
    public static Brush Sprite(Color c, double alpha)
    {
        int a = (int)Math.Round(Math.Clamp(alpha, 0, 1) * 31);
        uint key = (uint)(a << 24 | (c.R & 0xFC) << 16 | (c.G & 0xFC) << 8 | (c.B & 0xFC));
        if (Sprites.TryGetValue(key, out var b)) return b;
        double k = a / 31.0;
        var g = new RadialGradientBrush(new GradientStopCollection
        {
            new(Palette.WithAlpha(c, k), 0),
            new(Palette.WithAlpha(c, 0.55 * k), 0.22),
            new(Palette.WithAlpha(c, 0.12 * k), 0.55),
            new(Palette.WithAlpha(c, 0), 1),
        });
        g.Freeze();
        if (Sprites.Count > 3000) Sprites.Clear();
        Sprites[key] = g;
        return g;
    }

    public static void Stamp(DrawingContext dc, Color c, double x, double y, double r, double alpha = 1)
    {
        if (r <= 0.5 || alpha <= 0.01) return;
        dc.DrawEllipse(Sprite(c, alpha), null, new Point(x, y), r, r);
    }
}

/// <summary>Junta muchas líneas en una sola geometría para dibujarlas de una vez.</summary>
internal sealed class LineBatch
{
    private StreamGeometry? _g;
    private StreamGeometryContext? _ctx;

    public void Add(double x0, double y0, double x1, double y1)
    {
        if (_ctx == null)
        {
            _g = new StreamGeometry();
            _ctx = _g.Open();
        }
        _ctx.BeginFigure(new Point(x0, y0), false, false);
        _ctx.LineTo(new Point(x1, y1), true, false);
    }

    public void Draw(DrawingContext dc, Pen pen)
    {
        if (_ctx == null) return;
        _ctx.Close();
        _g!.Freeze();
        dc.DrawGeometry(null, pen, _g);
        _ctx = null;
        _g = null;
    }
}

/// <summary>Un mundo de Entornos. Guarda su estado en proporciones, así la vista previa y el monitor se ven igual.</summary>
internal abstract class EnvScene
{
    private double _at;

    /// <summary>Paso independiente de los FPS: las constantes están escritas para 60 fps.</summary>
    protected double Step(double time)
    {
        double dt = _at > 0 ? Math.Min(50, Math.Max(4, time - _at)) : 16.667;
        _at = time;
        return dt / 16.667;
    }

    /// <summary>Al volver a este mundo tras un rato, sin saltos raros.</summary>
    public void Wake(double time)
    {
        if (_at > 0 && time - _at > 500) _at = 0;
    }

    public abstract void Draw(DrawingContext dc, EnvFrame f);
}

// --------------------------------------------------------------------------------------------
//  Anillo central (el visualizador "Anillo", en medio de la galaxia y del viaje a la luz)
// --------------------------------------------------------------------------------------------

internal sealed class EnvCentreRing
{
    private const int Half = 48;
    private const int Groups = 14;
    private readonly double[] _values = new double[Half];
    private double _spin, _at;

    public void Draw(DrawingContext dc, EnvFrame f)
    {
        double size = Math.Min(f.Width, f.Height) * 0.62;
        double cx = f.Width / 2, cy = f.Height / 2;
        double radius = size * 0.26, maxSpoke = size * 0.19;

        double dt = _at > 0 ? Math.Min(50, Math.Max(4, f.Time - _at)) : 16.667;
        _at = f.Time;
        _spin += (0.00022 + f.Level * 0.0012) * dt;

        double ratio = (double)f.Bands.Length / Half;
        for (int i = 0; i < Half; i++)
        {
            int from = (int)Math.Floor(i * ratio), to = Math.Max(from + 1, (int)Math.Floor((i + 1) * ratio));
            double peak = 0;
            for (int j = from; j < to && j < f.Bands.Length; j++) peak = Math.Max(peak, f.Bands[j]);
            _values[i] = peak;
        }

        double lw = Math.Max(2, Math.PI * radius / Half * 0.5);
        double blur = 8 + f.Beat * 16;
        var batches = new LineBatch[Groups];
        for (int g = 0; g < Groups; g++) batches[g] = new LineBatch();
        var glowBatch = new LineBatch();
        for (int i = 0; i < Half; i++)
        {
            double t = i / (double)(Half - 1);
            int g = Math.Min(Groups - 1, (int)Math.Floor(t * Groups));
            double outer = radius + Math.Max(1.5, maxSpoke * _values[i]);
            for (int side = 0; side < 2; side++)
            {
                double a = (side == 0 ? t : -t) * Math.PI - Math.PI / 2 + _spin;
                double cos = Math.Cos(a), sin = Math.Sin(a);
                batches[g].Add(cx + cos * radius, cy + sin * radius, cx + cos * outer, cy + sin * outer);
                glowBatch.Add(cx + cos * radius, cy + sin * radius, cx + cos * outer, cy + sin * outer);
            }
        }
        // El resplandor (shadowBlur en Weyv): un trazo ancho y tenue debajo.
        glowBatch.Draw(dc, Paint.Pen(EnvDraw.Whiten(f.Stops[1], 0.3), 0.09, lw + blur * 0.9));
        for (int g = 0; g < Groups; g++)
            batches[g].Draw(dc, Paint.Pen(EnvDraw.Mix(f.Stops, g / (double)(Groups - 1)), 1, lw));

        double core = radius * (0.74 + f.Bass * 0.16 + f.Beat * 0.05);
        var disc = new RadialGradientBrush(new GradientStopCollection
        {
            new(Palette.WithAlpha(f.Stops[0], 0.45), 0.1),
            new(Palette.WithAlpha(f.Stops[2], 0.04), 1),
        });
        disc.Freeze();
        dc.DrawEllipse(disc, null, new Point(cx, cy), core, core);
        dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.16 + f.Beat * 0.2, 1.25), new Point(cx, cy), radius - 5, radius - 5);
    }
}

// --------------------------------------------------------------------------------------------
//  Intenso: viaje a la velocidad de la luz
// --------------------------------------------------------------------------------------------

internal sealed class EnvWarp : EnvScene
{
    private const int Colours = 4, Depths = 4, Trail = 6;
    private double[] _x = Array.Empty<double>(), _y = Array.Empty<double>(), _z = Array.Empty<double>(), _hue = Array.Empty<double>();
    private double _glide;
    private readonly EnvCentreRing _ring = new();
    private readonly LineBatch[] _b = new LineBatch[Colours * Depths * Trail];

    private void Reset(int i, bool far)
    {
        _x[i] = EnvDraw.R() * 2 - 1;
        _y[i] = EnvDraw.R() * 2 - 1;
        _z[i] = far ? 1 : 0.1 + EnvDraw.R() * 0.9;
        _hue[i] = EnvDraw.R();
    }

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height;
        int count = EnvDraw.Population(w, h, 2400, 70, 820);
        if (_x.Length != count)
        {
            _x = new double[count]; _y = new double[count]; _z = new double[count]; _hue = new double[count];
            for (int i = 0; i < count; i++) Reset(i, false);
        }
        double target = 0.0028 + f.Level * 0.014 + f.Bass * 0.006 + f.Beat * 0.01;
        _glide += (target - _glide) * (1 - Math.Pow(0.9, k));
        double speed = _glide * k;
        double cx = w / 2, cy = h / 2, scale = Math.Max(w, h) * 0.5;

        EnvDraw.Stamp(dc, EnvDraw.Mix(f.Stops, 0.5), cx, cy, Math.Min(w, h) * (0.22 + f.Bass * 0.2));

        for (int i = 0; i < _b.Length; i++) _b[i] ??= new LineBatch();
        for (int i = 0; i < count; i++)
        {
            _z[i] -= speed;
            if (_z[i] <= 0.02) { Reset(i, true); continue; }
            double z = _z[i];
            double x1 = cx + _x[i] / z * scale * 0.5, y1 = cy + _y[i] / z * scale * 0.5;
            if (x1 < -20 || x1 > w + 20 || y1 < -20 || y1 > h + 20) { Reset(i, true); continue; }
            int depth = Math.Min(Depths - 1, (int)Math.Floor((1 - z) * Depths));
            int colour = Math.Min(Colours - 1, (int)Math.Floor(_hue[i] * Colours));
            // La estela: cada tramo es un fotograma anterior, más tenue (Weyv borra el 42 % por fotograma).
            for (int m = 0; m < Trail; m++)
            {
                double za = z + speed * m, zb = z + speed * (m + 1);
                if (zb > 1.02) break;
                _b[(colour * Depths + depth) * Trail + m].Add(
                    cx + _x[i] / zb * scale * 0.5, cy + _y[i] / zb * scale * 0.5,
                    cx + _x[i] / za * scale * 0.5 + 0.01, cy + _y[i] / za * scale * 0.5);
            }
        }
        for (int c = 0; c < Colours; c++)
        {
            Color rgb = EnvDraw.Mix(f.Stops, c / (double)(Colours - 1));
            for (int d = 0; d < Depths; d++)
                for (int m = 0; m < Trail; m++)
                    _b[(c * Depths + d) * Trail + m].Draw(dc, Paint.Pen(rgb, (0.25 + d * 0.22) * Math.Pow(0.58, m), 0.6 + d * 0.75));
        }
        _ring.Draw(dc, f);
    }
}

// --------------------------------------------------------------------------------------------
//  Enérgico: túnel de neón
// --------------------------------------------------------------------------------------------

internal sealed class EnvTunnel : EnvScene
{
    private const int Rings = 22, Points = 96;
    private double _travel, _twist;
    private readonly Point[] _pts = new Point[Points + 1];

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height, time = f.Time;
        double dTravel = (0.0016 + f.Level * 0.006 + f.Beat * 0.004) * k, dTwist = (0.0014 + f.Level * 0.004) * k;
        _travel += dTravel;
        _twist += dTwist;
        double reach = Math.Sqrt(w * w + h * h) * 0.62;
        double swayX = Math.Sin(time * 0.00031) * w * 0.08, swayY = Math.Cos(time * 0.00023) * h * 0.06;

        // Weyv borra el 55 % por fotograma: quedan dos ecos tenues de los fotogramas anteriores.
        for (int ghost = 2; ghost >= 0; ghost--)
        for (int ring = 0; ring < Rings; ring++)
        {
            double d = (ring / (double)Rings + _travel - dTravel * ghost) % 1;
            if (d < 0) d += 1;
            double radius = reach * Math.Pow(d, 2.4) + 2;
            if (radius < 3) continue;
            double bend = 1 - d;
            double cx = w / 2 + swayX * bend, cy = h / 2 + swayY * bend;
            // Weyv deja estela (borra el 55 % por fotograma): el anillo se ve algo más brillante.
            double alpha = Math.Sin(d * Math.PI) * 0.75 * Math.Pow(0.45, ghost);
            double push = 0.22 + f.Level * 0.3;
            double rotate = _twist - dTwist * ghost + d * 2.2;
            for (int i = 0; i <= Points; i++)
            {
                double t = i / (double)Points, a = t * Math.PI * 2 + rotate;
                double r = radius * (1 + EnvDraw.Mirrored(f.Bands, t) * push);
                _pts[i] = new Point(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r);
            }
            dc.DrawGeometry(null, Paint.Pen(EnvDraw.Mix(f.Stops, EnvDraw.PingPong(d * 1.6 + time * 0.00006)), alpha, 0.8 + d * d * 4),
                Paint.Poly(_pts, Points + 1, false, false));
        }
        EnvDraw.Stamp(dc, EnvDraw.Mix(f.Stops, 0), w / 2 + swayX, h / 2 + swayY, Math.Min(w, h) * (0.1 + f.Beat * 0.08));
    }
}

// --------------------------------------------------------------------------------------------
//  Ruta: sol synthwave, montañas del espectro y rejilla que avanza
// --------------------------------------------------------------------------------------------

internal sealed class EnvHorizon : EnvScene
{
    private const int Peaks = 64;
    private double _scroll;
    private double[] _sx = Array.Empty<double>(), _sy = Array.Empty<double>(), _sp = Array.Empty<double>(), _ss = Array.Empty<double>();
    private readonly Point[] _ridge = new Point[Peaks + 1];
    private readonly Point[] _land = new Point[Peaks + 3];

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height, time = f.Time;
        double line = h * 0.6, cx = w / 2;
        Color top = EnvDraw.Mix(f.Stops, 0), low = EnvDraw.Mix(f.Stops, 1), mid = EnvDraw.Mix(f.Stops, 0.5);

        if (_sx.Length == 0)
        {
            _sx = new double[140]; _sy = new double[140]; _sp = new double[140]; _ss = new double[140];
            for (int i = 0; i < 140; i++) { _sx[i] = EnvDraw.R(); _sy[i] = Math.Pow(EnvDraw.R(), 1.6); _sp[i] = EnvDraw.R() * Math.PI * 2; _ss[i] = 0.4 + EnvDraw.R() * 1.1; }
        }
        for (int i = 0; i < _sx.Length; i++)
        {
            double a = (0.25 + 0.35 * Math.Sin(time * 0.0012 + _sp[i])) * (0.4 + _sy[i] * 0.6);
            if (a <= 0) continue;
            dc.DrawRectangle(Paint.Brush(Colors.White, a), null, new Rect(_sx[i] * w, _sy[i] * line * 0.85, _ss[i], _ss[i]));
        }

        double sunR = Math.Min(w, h) * 0.22 * (1 + f.Bass * 0.06 + f.Beat * 0.03);
        double sunY = line - sunR * 0.42;
        EnvDraw.Stamp(dc, mid, cx, sunY, sunR * 2.6);

        // El disco, solo por encima del horizonte, con franjas que se ensanchan hacia abajo.
        dc.PushClip(new EllipseGeometry(new Point(cx, sunY), sunR, sunR));
        var sunFill = new LinearGradientBrush(top, low, new Point(0, sunY - sunR), new Point(0, sunY + sunR)) { MappingMode = BrushMappingMode.Absolute };
        sunFill.Freeze();
        dc.DrawRectangle(sunFill, null, new Rect(cx - sunR, sunY - sunR, sunR * 2, line - (sunY - sunR)));
        const int slats = 7;
        double drift = (time * 0.00004) % (1.0 / slats);
        for (int i = 0; i < slats; i++)
        {
            double p = i / (double)slats + drift;
            double y = sunY - sunR * 0.3 + (line - sunY + sunR * 0.3) * p;
            dc.DrawRectangle(Brushes.Black, null, new Rect(cx - sunR, y, sunR * 2, 1 + p * sunR * 0.12));
        }
        dc.Pop();

        // Montañas con la forma del espectro, oscuras para tapar el sol.
        double rise = h * 0.2;
        double baseY = line + (h - line) * 0.22;
        _land[0] = new Point(0, baseY);
        for (int i = 0; i <= Peaks; i++)
        {
            double t = i / (double)Peaks;
            double valley = 0.35 + 0.65 * Math.Pow(Math.Abs(t * 2 - 1), 0.8);
            double y = line - Math.Pow(EnvDraw.Mirrored(f.Bands, t), 1.2) * rise * valley - valley * rise * 0.12;
            _ridge[i] = new Point(t * w, y);
            _land[i + 1] = _ridge[i];
        }
        _land[Peaks + 2] = new Point(w, baseY);
        double horizonAt = rise * 1.2 / (rise * 1.2 + (baseY - line));
        Color shadeC = Color.FromRgb(6, 5, 14);
        var shade = new LinearGradientBrush(new GradientStopCollection
        {
            new(Palette.WithAlpha(shadeC, 0.96), 0),
            new(Palette.WithAlpha(shadeC, 0.96), horizonAt),
            new(Palette.WithAlpha(shadeC, 0.55), horizonAt + (1 - horizonAt) * 0.35),
            new(Palette.WithAlpha(shadeC, 0), 1),
        }, new Point(0, line - rise * 1.2), new Point(0, baseY)) { MappingMode = BrushMappingMode.Absolute };
        shade.Freeze();
        dc.DrawGeometry(shade, null, Paint.Poly(_land, Peaks + 3, true, true));
        dc.DrawGeometry(null, Paint.Pen(low, 0.85, 1.4), Paint.Poly(_ridge, Peaks + 1, false, false));

        // El suelo: rejilla en perspectiva que viene hacia ti.
        _scroll = (_scroll + (0.004 + f.Level * 0.018) * k) % 1;
        double floor = h - line;
        var grid = new LinearGradientBrush(new GradientStopCollection
        {
            new(Palette.WithAlpha(low, 0), 0),
            new(Palette.WithAlpha(low, Math.Min(1, 0.35 + f.Beat * 0.3)), 0.25),
            new(Palette.WithAlpha(mid, 0.9), 1),
        }, new Point(0, line), new Point(0, h)) { MappingMode = BrushMappingMode.Absolute };
        grid.Freeze();
        var pen = new Pen(grid, 1.2);
        pen.Freeze();
        var lines = new LineBatch();
        const int rows = 14;
        for (int i = 0; i < rows; i++)
        {
            double p = (i + _scroll) / rows;
            double y = line + floor * Math.Pow(p, 2.2);
            lines.Add(0, y, w, y);
        }
        const int columns = 24;
        for (int i = -columns; i <= columns; i++)
        {
            double spread = i / (double)columns;
            lines.Add(cx + spread * w * 0.05, line, cx + spread * w * 1.6, h);
        }
        lines.Draw(dc, pen);
    }
}

// --------------------------------------------------------------------------------------------
//  Calma: polvo de luz que flota
// --------------------------------------------------------------------------------------------

internal sealed class EnvDrift : EnvScene
{
    private struct Mote { public double X, Y, Vx, Vy, Size, Hue, Phase; }
    private Mote[] _m = Array.Empty<Mote>();

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height, time = f.Time;
        int count = EnvDraw.Population(w, h, 6500, 40, 320);
        if (_m.Length != count)
        {
            _m = new Mote[count];
            for (int i = 0; i < count; i++)
                _m[i] = new Mote { X = EnvDraw.R(), Y = EnvDraw.R(), Size = 0.5 + EnvDraw.R(), Hue = EnvDraw.R(), Phase = EnvDraw.R() * Math.PI * 2 };
        }
        double minSide = Math.Min(w, h);
        double pace = (0.35 + f.Level * 1.6 + f.Beat * 0.8) * k;
        double aspect = h / w;
        double damp = Math.Pow(0.97, k);
        for (int i = 0; i < _m.Length; i++)
        {
            ref Mote m = ref _m[i];
            double angle = Math.Sin(m.X * 3.1 + time * 0.00017) * Math.Cos(m.Y * 2.7 - time * 0.00013) * Math.PI * 2;
            m.Vx += Math.Cos(angle) * 0.00003 * pace;
            m.Vy += (Math.Sin(angle) * 0.00003 - 0.000012) * pace;
            m.Vx *= damp; m.Vy *= damp;
            m.X += m.Vx * aspect * k;
            m.Y += m.Vy * k;
            if (m.X < -0.05) m.X += 1.1;
            if (m.X > 1.05) m.X -= 1.1;
            if (m.Y < -0.05) m.Y += 1.1;
            if (m.Y > 1.05) m.Y -= 1.1;

            double twinkle = 0.55 + 0.45 * Math.Sin(time * (0.0015 + f.Treble * 0.004) + m.Phase);
            double radius = minSide * 0.024 * m.Size * (0.6 + f.Bass * 0.9) * twinkle;
            double alpha = 0.35 + twinkle * 0.5;
            Color c = EnvDraw.Mix(f.Stops, m.Hue);
            double x = m.X * w, y = m.Y * h;
            // En Weyv las motas se suman fotograma a fotograma (borra solo el 30 %): halo de color y centro casi blanco.
            EnvDraw.Stamp(dc, c, x, y, radius * 1.1, Math.Min(1, alpha * 1.7));
            EnvDraw.Stamp(dc, EnvDraw.Whiten(c, 0.85), x, y, radius * 0.6, 1);
            // Un rastro corto hacia donde estaba.
            EnvDraw.Stamp(dc, c, x - m.Vx * aspect * w * 3, y - m.Vy * h * 3, radius * 0.7, alpha * 0.35);
        }
    }
}

// --------------------------------------------------------------------------------------------
//  Groove: ondas que salen con cada golpe
// --------------------------------------------------------------------------------------------

internal sealed class EnvRipples : EnvScene
{
    private sealed class Ring { public double X, Y, R, Life, Strength, Hue; }
    private readonly List<Ring> _rings = new();
    private double _lastBeat, _lastSpawn;

    private void Spawn(double time, double strength)
    {
        _rings.Add(new Ring { X = 0.2 + EnvDraw.R() * 0.6, Y = 0.2 + EnvDraw.R() * 0.6, Life = 1, Strength = strength, Hue = EnvDraw.R() });
        _lastSpawn = time;
        if (_rings.Count > 40) _rings.RemoveAt(0);
    }

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height, time = f.Time;
        if (_lastSpawn > time) _lastSpawn = 0;
        if (f.Beat > 0.5 && _lastBeat <= 0.5 && time - _lastSpawn > 160) Spawn(time, 0.6 + f.Beat * 0.4);
        else if (time - _lastSpawn > 2200) Spawn(time, 0.45);
        _lastBeat = f.Beat;

        double minSide = Math.Min(w, h);
        double reach = Math.Sqrt(w * w + h * h) * 0.5;
        EnvDraw.Stamp(dc, EnvDraw.Mix(f.Stops, 0.5), w / 2, h / 2, minSide * (0.35 + f.Level * 0.25));

        _rings.RemoveAll(r => r.Life <= 0);
        foreach (var ring in _rings)
        {
            ring.R += reach * (0.0035 + f.Level * 0.004) * k;
            ring.Life -= 0.0065 * k;
            if (ring.Life <= 0) continue;
            Color rgb = EnvDraw.Mix(f.Stops, ring.Hue);
            var c = new Point(ring.X * w, ring.Y * h);
            double alpha = ring.Life * ring.Strength;
            for (int echo = 0; echo < 3; echo++)
            {
                double r = ring.R * (1 - echo * 0.14);
                if (r <= 0) continue;
                dc.DrawEllipse(null, Paint.Pen(rgb, alpha * (0.8 - echo * 0.25), (2.2 - echo * 0.6) * (1 + f.Bass * 0.8)), c, r, r);
            }
        }
    }
}

// --------------------------------------------------------------------------------------------
//  Melancólico: lluvia de colores que cae con el espectro
// --------------------------------------------------------------------------------------------

internal sealed class EnvRain : EnvScene
{
    private const int Buckets = 5, Pieces = 8, PieceFrames = 4;
    private double[][] _drops = Array.Empty<double[]>();
    private double[] _jitter = Array.Empty<double>();
    private readonly LineBatch[] _b = new LineBatch[Buckets * Pieces];
    private readonly List<double> _heads = new();

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height;
        int count = (int)Math.Round(Math.Max(14, Math.Min(140, w / 18)));
        if (_drops.Length != count)
        {
            _drops = new double[count][];
            _jitter = new double[count];
            for (int c = 0; c < count; c++)
            {
                _drops[c] = new[] { EnvDraw.R(), EnvDraw.R() * 0.5 - 0.5 };
                _jitter[c] = 0.7 + EnvDraw.R() * 0.6;
            }
        }
        for (int i = 0; i < _b.Length; i++) _b[i] ??= new LineBatch();
        _heads.Clear();
        double slot = w / count;
        for (int c = 0; c < count; c++)
        {
            double t = (c + 0.5) / count;
            double v = EnvDraw.Mirrored(f.Bands, t);
            double fallFrame = (0.0025 + v * 0.02 + f.Level * 0.004) * _jitter[c];
            double fall = fallFrame * k;
            double x = (c + 0.5) * slot;
            int bucket = Math.Min(Buckets - 1, (int)Math.Floor(v * 1.6 * Buckets));
            var drops = _drops[c];
            for (int i = 0; i < drops.Length; i++)
            {
                double y0 = drops[i], y1 = y0 + fall;
                drops[i] = y1 > 1.05 ? -EnvDraw.R() * 0.3 : y1;
                if (y1 < 0) continue;
                // La estela larga de Weyv (borra solo el 10 % por fotograma), en tramos cada vez más tenues.
                for (int p = 0; p < Pieces; p++)
                {
                    double a = y1 - fallFrame * PieceFrames * p, b = y1 - fallFrame * PieceFrames * (p + 1);
                    if (a < 0) break;
                    _b[bucket * Pieces + p].Add(x, Math.Max(0, b) * h, x, a * h + 0.5);
                }
                if (v > 0.45) { _heads.Add(x); _heads.Add(y1 * h); }
            }
        }
        for (int b = 0; b < Buckets; b++)
        {
            Color rgb = EnvDraw.Mix(f.Stops, b / (double)(Buckets - 1));
            double width = Math.Max(1.2, slot * (0.12 + b * 0.04));
            for (int p = 0; p < Pieces; p++)
                _b[b * Pieces + p].Draw(dc, Paint.Pen(rgb, Math.Min(1, (0.5 + b * 0.1) * 1.25) * Math.Pow(0.9, PieceFrames * p + 1.5), width));
        }
        double head = Math.Max(1.5, slot * 0.14);
        var white = Paint.Brush(Colors.White, 0.85);
        for (int i = 0; i < _heads.Count; i += 2)
            dc.DrawRectangle(white, null, new Rect(_heads[i] - head / 2, _heads[i + 1] - head, head, head * 1.6));
    }
}

// --------------------------------------------------------------------------------------------
//  Soñador: galaxia en espiral
// --------------------------------------------------------------------------------------------

internal sealed class EnvGalaxy : EnvScene
{
    private const int Arms = 3, Buckets = 6, Trail = 3;
    private struct Star { public double R, Offset, Lift; public int Arm; }
    private Star[] _s = Array.Empty<Star>();
    private double _spin;
    private readonly EnvCentreRing _ring = new();
    private readonly LineBatch[] _b = new LineBatch[Buckets];

    public override void Draw(DrawingContext dc, EnvFrame f)
    {
        double k = Step(f.Time);
        double w = f.Width, h = f.Height;
        int count = EnvDraw.Population(w, h, 420, 300, 4000);
        if (_s.Length != count)
        {
            _s = new Star[count];
            for (int i = 0; i < count; i++)
            {
                double r = Math.Pow(EnvDraw.R(), 0.7);
                _s[i] = new Star { R = r, Arm = (int)Math.Floor(EnvDraw.R() * Arms), Offset = (EnvDraw.R() - 0.5) * (0.25 + r * 0.9), Lift = (EnvDraw.R() - 0.5) * 0.06 };
            }
        }
        double dSpin = (0.0012 + f.Level * 0.006 + f.Beat * 0.003) * k;
        _spin += dSpin;
        double cx = w / 2, cy = h / 2;
        double reach = Math.Max(w, h) * 0.48;
        const double tilt = 0.52, lean = -0.35;
        double cosL = Math.Cos(lean), sinL = Math.Sin(lean);
        double minSide = Math.Min(w, h);

        EnvDraw.Stamp(dc, EnvDraw.Mix(f.Stops, 0), cx, cy, minSide * (0.16 + f.Bass * 0.1));
        EnvDraw.Stamp(dc, Colors.White, cx, cy, minSide * (0.035 + f.Beat * 0.02));

        for (int i = 0; i < Buckets; i++) _b[i] ??= new LineBatch();
        for (int i = 0; i < _s.Length; i++)
        {
            ref Star s = ref _s[i];
            double band = f.Bands[Math.Min(f.Bands.Length - 1, (int)Math.Floor(s.R * f.Bands.Length * 0.9))];
            double radius = s.R * reach * (1 + band * 0.12);
            double baseA = s.Arm / (double)Arms * Math.PI * 2 + s.R * 4.2 + s.Offset;
            double a1 = baseA + _spin * (1.6 - s.R);
            double a0 = baseA + (_spin - dSpin * Trail) * (1.6 - s.R);
            // Un trazo corto del camino reciente: la estela que deja Weyv al borrar solo el 38 % por fotograma.
            double px1 = Math.Cos(a1) * radius, py1 = Math.Sin(a1) * radius * tilt + s.Lift * reach;
            double px0 = Math.Cos(a0) * radius, py0 = Math.Sin(a0) * radius * tilt + s.Lift * reach;
            _b[Math.Min(Buckets - 1, (int)Math.Floor(s.R * Buckets))].Add(
                cx + px0 * cosL - py0 * sinL, cy + px0 * sinL + py0 * cosL,
                cx + px1 * cosL - py1 * sinL, cy + px1 * sinL + py1 * cosL);
        }
        for (int b = 0; b < Buckets; b++)
        {
            double size = Math.Max(1, minSide * (0.0034 - b * 0.0003));
            Color c = EnvDraw.Mix(f.Stops, b / (double)(Buckets - 1));
            if (b < 2) c = EnvDraw.Whiten(c, 0.55 - b * 0.25);   // el núcleo denso se suma hasta casi blanco
            _b[b].Draw(dc, Paint.Pen(c, 0.8 - b * 0.07, size));
        }
        _ring.Draw(dc, f);
    }
}
