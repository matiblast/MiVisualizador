using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Viaje entre estrellas que acelera con los bajos.</summary>
internal sealed class StarfieldEffect : Effect
{
    private const int Count = 460;
    private readonly double[] _x = new double[Count];
    private readonly double[] _y = new double[Count];
    private readonly double[] _z = new double[Count];
    private readonly double[] _tint = new double[Count];
    private double _speed = 0.1;
    private bool _ready;

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Viaje", "Puntos", "Espiral" };
    public override string[] Modes => ModeNames;

    private void Respawn(VisualContext c, int i, bool anywhere)
    {
        _x[i] = c.Rand(-1, 1);
        _y[i] = c.Rand(-1, 1);
        _z[i] = anywhere ? c.Rand(0.05, 1) : 1;
        _tint[i] = c.Rng.NextDouble();
    }

    public override void Update(VisualContext c)
    {
        if (!_ready)
        {
            for (int i = 0; i < Count; i++) Respawn(c, i, true);
            _ready = true;
        }
        var a = c.Audio;
        double target = 0.07 + a.Bass * 0.9 + a.BeatPulse * 0.6;
        _speed += (target - _speed) * (1 - Math.Exp(-c.Dt * 5));
        for (int i = 0; i < Count; i++)
        {
            _z[i] -= _speed * c.Dt;
            if (_z[i] <= 0.02) Respawn(c, i, false);
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double cx = c.Width / 2, cy = c.Height / 2;
        double scale = Math.Max(c.Width, c.Height) * 0.35;
        double trail = 0.02 + _speed * 0.25;

        // Núcleo de color saturado (no gris) que se desvanece suave; más discreto si cubre la pantalla.
        Color tint = Palette.Lerp(c.Palette[2], c.Palette[3], 0.35);
        double strength = (Covering ? 0.14 : 0.22) + c.Audio.Bass * 0.22;
        var core = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(Palette.Lerp(tint, Colors.White, 0.25), strength), 0),
                new(Palette.WithAlpha(tint, strength * 0.45), 0.4),
                new(Palette.WithAlpha(tint, 0), 1),
            });
        core.Freeze();
        dc.DrawEllipse(core, null, new Point(cx, cy), scale * 0.6, scale * 0.6);

        for (int i = 0; i < Count; i++)
        {
            double z = _z[i];
            double sx = _x[i], sy = _y[i];
            if (Mode == 2) Spin(c.Time, z, ref sx, ref sy);
            var p = new Point(cx + sx / z * scale, cy + sy / z * scale);
            if (p.X < -20 || p.X > c.Width + 20 || p.Y < -20 || p.Y > c.Height + 20)
            {
                _z[i] = 0; // se reubica en el próximo Update
                continue;
            }
            double near = Math.Pow(1 - z, 1.3);
            Color col = Palette.Lerp(Colors.White, c.Palette.Sample(_tint[i]), 0.55);
            if (Mode == 1)
            {
                double s = 0.6 + near * 3.2;
                dc.DrawEllipse(Paint.Brush(col, 0.12 * near), null, p, s * 3, s * 3);
                dc.DrawEllipse(Paint.Brush(col, 0.3 + near * 0.7), null, p, s, s);
                continue;
            }
            double z2 = Math.Min(1, z + trail);
            double tx = _x[i], ty = _y[i];
            if (Mode == 2) Spin(c.Time, z2, ref tx, ref ty);
            var tail = new Point(cx + tx / z2 * scale, cy + ty / z2 * scale);
            dc.DrawLine(Paint.Pen(col, 0.15 + near * 0.85, 0.6 + near * 2.6), tail, p);
        }
    }

    private static void Spin(double time, double z, ref double x, ref double y)
    {
        double ang = time * 0.35 + z * 2.4;
        double cs = Math.Cos(ang), sn = Math.Sin(ang);
        (x, y) = (x * cs - y * sn, x * sn + y * cs);
    }
}
