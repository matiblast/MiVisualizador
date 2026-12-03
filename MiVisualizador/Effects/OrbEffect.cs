using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Esfera que late con los bajos; el contorno se deforma con los medios.</summary>
internal sealed class OrbEffect : Effect
{
    private const int Points = 180;
    private readonly Point[] _pts = new Point[Points];
    private readonly double[] _shape = new double[Points];
    private double _rotation;
    private double _scale = 1;

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Esfera", "Anillo", "Portada", "Alambre" };
    public override string[] Modes => ModeNames;
    public override bool ShowsMediaInfo => Mode == 2;

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        _rotation += c.Dt * (0.12 + a.Mid * 0.7);
        double targetScale = 1 + a.Bass * 0.3 + a.BeatPulse * 0.1;
        _scale += (targetScale - _scale) * (1 - Math.Exp(-c.Dt * (targetScale > _scale ? 25 : 6)));

        // Contorno simétrico: cada mitad recorre las frecuencias medias.
        for (int i = 0; i < Points; i++)
        {
            double u = (double)i / Points;
            double m = u < 0.5 ? u * 2 : (1 - u) * 2;
            int idx = 34 + (int)(m * 70);
            double v = (a.Fine[Math.Max(0, idx - 1)] + a.Fine[idx] * 2 + a.Fine[Math.Min(AudioFrame.FineCount - 1, idx + 1)]) / 4;
            _shape[i] += (v - _shape[i]) * (1 - Math.Exp(-c.Dt * 18));
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var a = c.Audio;
        var center = new Point(c.Width / 2, c.Height / 2);
        double baseR = Math.Min(c.Width, c.Height) * 0.27;
        double r = baseR * _scale;
        if (Mode == 3)
        {
            RenderWire(dc, c, center, Math.Min(c.Width, c.Height) * 0.36 * _scale);
            return;
        }

        // Halo exterior.
        var halo = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(c.Palette[1], 0.45 + a.Bass * 0.3), 0.35),
                new(Palette.WithAlpha(c.Palette[2], 0.15), 0.65),
                new(Colors.Transparent, 1),
            });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, r * 2.1, r * 2.1);

        for (int i = 0; i < Points; i++)
        {
            double ang = 2 * Math.PI * i / Points + _rotation;
            double wobble = 0.035 * Math.Sin(ang * 5 + c.Time * 2.2) * (0.3 + a.Treble);
            double rr = r * (1 + _shape[i] * 0.26 + wobble);
            _pts[i] = new Point(center.X + Math.Cos(ang) * rr, center.Y + Math.Sin(ang) * rr);
        }
        var body = Paint.Poly(_pts, Points, closed: true, filled: true);

        if (Mode == 1)
        {
            // Anillo: rayos desde el círculo base hacia fuera.
            for (int i = 0; i < Points; i += 2)
            {
                double ang = 2 * Math.PI * i / Points + _rotation;
                var dir = new Vector(Math.Cos(ang), Math.Sin(ang));
                Color col = c.Palette.Sample((double)i / Points);
                var p0 = center + dir * r * 0.92;
                var p1 = center + dir * (r * 0.95 + _shape[i] * r * 0.7);
                dc.DrawLine(Paint.Pen(col, 0.25, 6), p0, p1);
                dc.DrawLine(Paint.Pen(Palette.Lerp(col, Colors.White, 0.3), 0.95, 2.2), p0, p1);
            }
            dc.DrawEllipse(null, Paint.Pen(c.Palette[1], 0.7, 2), center, r * 0.88, r * 0.88);
            dc.DrawEllipse(null, Paint.Pen(c.Palette[3], 0.25 + a.BeatPulse * 0.5, 1.2), center, r * 0.8, r * 0.8);
            return;
        }
        if (Mode == 2)
        {
            dc.DrawGeometry(null, Paint.Pen(c.Palette[0], 0.25, 16), body);
            dc.DrawGeometry(Paint.Brush(c.Palette[2], 0.6), Paint.Pen(Palette.Lerp(Colors.White, c.Palette[0], 0.4), 0.9, 2.5), body);
            DrawArtCircle(dc, c, center, r * 0.9);
            dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.35, 1.5), center, r * 0.9, r * 0.9);
            double tw = Math.Min(c.Width * 0.3, 360);
            double tx = center.X + r * 1.6 + 20;
            if (tx + 80 < c.Width) DrawSongText(dc, c, tx, center.Y, Math.Min(tw, c.Width - tx - 10));
            return;
        }

        var fill = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.Lerp(Colors.White, c.Palette[0], 0.35), 0),
                new(c.Palette[1], 0.45),
                new(c.Palette[3], 0.85),
                new(Palette.WithAlpha(c.Palette[2], 0.9), 1),
            })
        { GradientOrigin = new Point(0.38, 0.32), Center = new Point(0.45, 0.42) };
        fill.Freeze();

        dc.DrawGeometry(null, Paint.Pen(c.Palette[0], 0.18, 14), body);
        dc.DrawGeometry(fill, Paint.Pen(Palette.Lerp(Colors.White, c.Palette[0], 0.4), 0.9, 2), body);

        // Brillo especular.
        var shine = new RadialGradientBrush(Palette.WithAlpha(Colors.White, 0.55), Colors.Transparent);
        shine.Freeze();
        dc.DrawEllipse(shine, null, new Point(center.X - r * 0.32, center.Y - r * 0.36), r * 0.32, r * 0.22);
    }
    /// <summary>
    /// Esfera de alambre: paralelos y meridianos en 3D que giran; el radio de cada paralelo se deforma con
    /// su banda de frecuencias y los cercanos brillan más que los del fondo.
    /// </summary>
    private void RenderWire(DrawingContext dc, VisualContext c, Point center, double R)
    {
        var a = c.Audio;
        double tilt = 0.35 + Math.Sin(c.Time * 0.3) * 0.08;      // inclinación hacia la cámara
        double spin = _rotation * 1.6;
        double ct = Math.Cos(tilt), st = Math.Sin(tilt);

        var halo = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(c.Palette[1], 0.22 + a.Bass * 0.25), 0.2),
                new(Palette.WithAlpha(c.Palette[2], 0.08), 0.6),
                new(Colors.Transparent, 1),
            });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, R * 1.9, R * 1.9);

        const int seg = 72;
        var pts = new Point[seg + 1];
        var depth = new double[seg + 1];

        void Strokes(Func<int, double, (double x, double y, double z)> f, int idx, Color col, double boost)
        {
            for (int i = 0; i <= seg; i++)
            {
                var (x, y, z) = f(idx, (double)i / seg * Math.PI * 2);
                // Giro alrededor del eje vertical y luego inclinación.
                double xr = x * Math.Cos(spin) + z * Math.Sin(spin);
                double zr = -x * Math.Sin(spin) + z * Math.Cos(spin);
                double yr = y * ct - zr * st;
                double zz = y * st + zr * ct;
                double persp = 1 / (1.8 - zz * 0.45);
                pts[i] = new Point(center.X + xr * R * persp * 1.4, center.Y + yr * R * persp * 1.4);
                depth[i] = zz;
            }
            // Tramos delante más brillantes y gruesos; los de detrás tenues.
            for (int i = 0; i < seg; i++)
            {
                double front = (depth[i] + depth[i + 1]) * 0.5;      // -1 detrás … 1 delante
                double alpha = (0.12 + 0.7 * Math.Pow((front + 1) / 2, 1.6)) * boost;
                double th = 0.7 + (front + 1) * 0.8;
                dc.DrawLine(Paint.Pen(col, Math.Min(1, alpha), th), pts[i], pts[i + 1]);
            }
        }

        // Paralelos: su radio sale del espectro (graves abajo, agudos arriba).
        const int lat = 13;
        for (int k = 1; k < lat; k++)
        {
            double phi = Math.PI * k / lat - Math.PI / 2;            // -90..90
            int band = Math.Clamp((int)((double)k / lat * 110) + 4, 0, AudioFrame.FineCount - 1);
            double push = 1 + a.Fine[band] * 0.28;
            Color col = Palette.Lerp(c.Palette.Sample((double)k / lat), Colors.White, 0.35);
            Strokes((_, t) =>
            {
                double rr = Math.Cos(phi) * push;
                return (Math.Cos(t) * rr, Math.Sin(phi), Math.Sin(t) * rr);
            }, k, col, 0.9 + a.Fine[band] * 0.5);
        }

        // Meridianos.
        const int lon = 10;
        for (int k = 0; k < lon; k++)
        {
            double th0 = Math.PI * k / lon;
            Color col = Palette.Lerp(c.Palette[1], Colors.White, 0.5);
            Strokes((_, t) =>
            {
                double y = Math.Sin(t), rr = Math.Cos(t);
                return (Math.Cos(th0) * rr, y, Math.Sin(th0) * rr);
            }, k, col, 0.55);
        }

        // Núcleo brillante que late con los golpes.
        var core = new RadialGradientBrush(Palette.WithAlpha(Colors.White, 0.35 + a.BeatPulse * 0.4), Colors.Transparent);
        core.Freeze();
        dc.DrawEllipse(core, null, center, R * 0.45, R * 0.45);
    }
}
