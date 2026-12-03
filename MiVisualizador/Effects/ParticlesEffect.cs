using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Partículas que salen disparadas con cada golpe de bajo y se desvanecen.</summary>
internal sealed class ParticlesEffect : Effect
{
    private struct Particle
    {
        public double X, Y, Vx, Vy, Life, MaxLife, Size, Hue;
    }

    private const int Max = 900;
    private readonly Particle[] _p = new Particle[Max];
    private int _count;
    private double _trickle;

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Explosión", "Fuente", "Lluvia" };
    public override string[] Modes => ModeNames;

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        double dt = c.Dt;
        double cx = c.Width / 2, cy = Mode == 1 ? c.Height + 4 : c.Height * 0.55;

        if (a.Beat)
            Emit(c, cx, cy, 45 + (int)(a.Bass * 90), 160 + a.Bass * 360);

        _trickle += a.Volume * (Mode == 2 ? 160 : 70) * dt;
        while (_trickle >= 1)
        {
            _trickle -= 1;
            Emit(c, cx, cy, 1, 60 + a.Volume * 140);
        }

        double drag = Math.Exp(-dt * 1.1);
        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _p[i];
            p.Life -= dt;
            if (p.Life <= 0 || p.X < -50 || p.X > c.Width + 50 || p.Y > c.Height + 50)
            {
                _p[i] = _p[--_count];
                i--;
                continue;
            }
            p.Vx *= drag;
            p.Vy = p.Vy * drag + (Mode == 1 ? 260 : 70) * dt; // gravedad
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
        }
    }

    private void Emit(VisualContext c, double x, double y, int n, double speed)
    {
        if (Mode == 0) { Burst(c, x, y, n, speed); return; }
        for (int i = 0; i < n && _count < Max; i++)
        {
            double life = c.Rand(1.2, 2.6);
            double vx, vy, px, py;
            if (Mode == 1)
            {
                // Fuente: chorro hacia arriba desde el centro de abajo.
                double ang = -Math.PI / 2 + c.Rand(-0.35, 0.35);
                double sp = (speed + 140) * c.Rand(0.7, 1.25);
                vx = Math.Cos(ang) * sp;
                vy = Math.Sin(ang) * sp * (c.Height / 260.0 + 0.4);
                px = x + c.Rand(-10, 10);
                py = y;
            }
            else
            {
                // Lluvia: cae desde arriba en todo el ancho; los golpes la aceleran.
                vx = c.Rand(-10, 10);
                vy = speed * c.Rand(0.6, 1.1);
                px = c.Rand(0, c.Width);
                py = -8;
                life = c.Height / Math.Max(40, vy) + 0.6;
            }
            _p[_count++] = new Particle
            {
                X = px, Y = py, Vx = vx, Vy = vy, Life = life, MaxLife = life,
                Size = c.Rand(1.2, 3.6),
                Hue = Mode == 2 ? px / Math.Max(1, c.Width) : c.Rng.NextDouble(),
            };
        }
    }

    private void Burst(VisualContext c, double x, double y, int n, double speed)
    {
        for (int i = 0; i < n && _count < Max; i++)
        {
            double ang = c.Rand(0, Math.PI * 2);
            double sp = speed * c.Rand(0.35, 1);
            double life = c.Rand(0.9, 2.2);
            _p[_count++] = new Particle
            {
                X = x + c.Rand(-6, 6),
                Y = y + c.Rand(-6, 6),
                Vx = Math.Cos(ang) * sp,
                Vy = Math.Sin(ang) * sp * 0.75 - 40,
                Life = life,
                MaxLife = life,
                Size = c.Rand(1.2, 3.6),
                Hue = c.Rng.NextDouble(),
            };
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var a = c.Audio;
        var center = new Point(c.Width / 2, c.Height * 0.55);
        double pulse = 18 + a.BeatPulse * 40 + a.Bass * 20;
        if (Mode == 1) center = new Point(c.Width / 2, c.Height);
        if (Mode != 2)
        {
        dc.DrawEllipse(Paint.Brush(c.Palette[1], 0.10 + a.BeatPulse * 0.2), null, center, pulse * 1.8, pulse * 1.8);
        dc.DrawEllipse(Paint.Brush(Palette.Lerp(c.Palette[0], Colors.White, 0.5), 0.35 + a.BeatPulse * 0.4), null, center, pulse * 0.4, pulse * 0.4);
        }

        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _p[i];
            double f = p.Life / p.MaxLife;
            Color col = c.Palette.Sample(p.Hue);
            var pt = new Point(p.X, p.Y);
            double s = p.Size * (0.5 + 0.5 * f);
            dc.DrawEllipse(Paint.Brush(col, f * 0.18), null, pt, s * 3.2, s * 3.2);
            dc.DrawEllipse(Paint.Brush(Palette.Lerp(col, Colors.White, 0.35), f * 0.95), null, pt, s, s);
        }
    }
}
