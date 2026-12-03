using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Puntos flotantes que se unen con líneas cuando suena fuerte.</summary>
internal sealed class ConstellationsEffect : Effect
{
    private const int Count = 85;
    private readonly double[] _x = new double[Count], _y = new double[Count];
    private readonly double[] _vx = new double[Count], _vy = new double[Count];
    private readonly double[] _phase = new double[Count];
    private bool _ready;

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Red", "Galaxia" };
    public override string[] Modes => ModeNames;
    private readonly double[] _px = new double[Count], _py = new double[Count];

    public override void Update(VisualContext c)
    {
        if (!_ready)
        {
            for (int i = 0; i < Count; i++)
            {
                _x[i] = c.Rng.NextDouble();
                _y[i] = c.Rng.NextDouble();
                double ang = c.Rand(0, Math.PI * 2), sp = c.Rand(0.008, 0.03);
                _vx[i] = Math.Cos(ang) * sp;
                _vy[i] = Math.Sin(ang) * sp;
                _phase[i] = c.Rand(0, Math.PI * 2);
            }
            _ready = true;
        }

        double boost = 1 + c.Audio.Volume * 2.5 + c.Audio.BeatPulse * 2;
        if (Mode == 1)
        {
            // Galaxia: _x es el radio (0..1) y _y el ángulo en vueltas; los de dentro giran más rápido.
            for (int i = 0; i < Count; i++)
                _y[i] += c.Dt * boost * 0.02 / (0.15 + _x[i]);
            return;
        }
        for (int i = 0; i < Count; i++)
        {
            _x[i] += _vx[i] * c.Dt * boost;
            _y[i] += _vy[i] * c.Dt * boost;
            if (_x[i] < 0 || _x[i] > 1) { _vx[i] = -_vx[i]; _x[i] = Math.Clamp(_x[i], 0, 1); }
            if (_y[i] < 0 || _y[i] > 1) { _vy[i] = -_vy[i]; _y[i] = Math.Clamp(_y[i], 0, 1); }
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var a = c.Audio;
        double w = c.Width, h = c.Height;
        double reach = Math.Min(w, h) * (0.12 + a.Volume * 0.55 + a.BeatPulse * 0.12);
        double reach2 = reach * reach;
        for (int i = 0; i < Count; i++)
        {
            if (Mode == 1)
            {
                double rad = 0.08 + _x[i] * 0.92, ang = _y[i] * Math.PI * 2;
                _px[i] = w / 2 + Math.Cos(ang) * rad * w * 0.46;
                _py[i] = h / 2 + Math.Sin(ang) * rad * h * 0.46;
            }
            else
            {
                _px[i] = _x[i] * w;
                _py[i] = _y[i] * h;
            }
        }
        double strength = Math.Clamp(a.Volume * 1.6 + a.BeatPulse * 0.4, 0, 1);

        if (strength > 0.02)
        {
            for (int i = 0; i < Count; i++)
            {
                double xi = _px[i], yi = _py[i];
                for (int j = i + 1; j < Count; j++)
                {
                    double dx = _px[j] - xi, dy = _py[j] - yi;
                    double d2 = dx * dx + dy * dy;
                    if (d2 >= reach2) continue;
                    double f = 1 - Math.Sqrt(d2) / reach;
                    Color col = c.Palette.Sample((_x[i] + _x[j]) / 2);
                    dc.DrawLine(Paint.Pen(col, f * strength * 0.85, 0.6 + f * 1.2), new Point(xi, yi), new Point(xi + dx, yi + dy));
                }
            }
        }

        for (int i = 0; i < Count; i++)
        {
            double tw = 0.5 + 0.5 * Math.Sin(c.Time * 2.4 + _phase[i]);
            double r = 1.4 + a.Treble * 2.5 + tw * 0.8;
            var p = new Point(_px[i], _py[i]);
            Color col = Palette.Lerp(Colors.White, c.Palette.Sample(_x[i]), 0.35);
            dc.DrawEllipse(Paint.Brush(col, 0.15 + strength * 0.2), null, p, r * 3, r * 3);
            dc.DrawEllipse(Paint.Brush(col, 0.6 + tw * 0.4), null, p, r, r);
        }
    }
}
