using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiVisualizador.Effects;

/// <summary>Humo de colores que sube desde abajo y la música agita.</summary>
internal sealed class FluidEffect : Effect
{
    private const int W = 128, H = 72, N = W * H, Emitters = 7;

    private double[] _d = new double[N], _t = new double[N], _u = new double[N], _v = new double[N];
    private double[] _d2 = new double[N], _t2 = new double[N], _u2 = new double[N], _v2 = new double[N];
    private readonly WriteableBitmap _bitmap = new(W, H, 96, 96, PixelFormats.Bgra32, null);
    private readonly int[] _pixels = new int[N];

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Humo", "Tinta", "Espejo" };
    public override string[] Modes => ModeNames;

    private static int I(int x, int y) => y * W + x;

    public override void Update(VisualContext c)
    {
        double dt = Math.Min(c.Dt, 0.05);
        var a = c.Audio;

        // Emisores repartidos abajo; cada uno responde a un tramo del espectro.
        for (int e = 0; e < Emitters; e++)
        {
            int from = e * AudioFrame.FineCount / Emitters, to = (e + 1) * AudioFrame.FineCount / Emitters;
            double lvl = 0;
            for (int k = from; k < to; k++) lvl += a.Fine[k];
            lvl /= to - from;
            // Cada emisor deambula por abajo y suelta una nube suave (gaussiana), no una columna.
            double ex = (e + 0.5) * W / Emitters + Math.Sin(c.Time * 0.37 + e * 2.1) * W / Emitters * 0.6;
            double ey = H - 3 - Math.Abs(Math.Sin(c.Time * 0.5 + e)) * 4;
            double sway = Math.Sin(c.Time * 1.1 + e * 1.7);
            double push = 0.25 + lvl * lvl * 2.0;
            const int rad = 5;
            for (int dy = -rad; dy <= rad; dy++)
            for (int dx = -rad; dx <= rad; dx++)
            {
                int x = (int)ex + dx, y = (int)ey + dy;
                if (x < 0 || x >= W || y < 0 || y >= H) continue;
                double g = Math.Exp(-(dx * dx + dy * dy) / (rad * rad * 0.35));
                int i = I(x, y);
                _d[i] += push * dt * 3.6 * g;
                _t[i] += ((double)e / (Emitters - 1) - _t[i]) * g * 0.25;
                _v[i] -= (14 + push * 30) * dt * 3 * g;
                _u[i] += sway * push * dt * 40 * g;
            }
        }

        // Golpe de bajo: soplo en el centro hacia afuera.
        if (a.Beat)
        {
            int cx = W / 2, cy = H / 2;
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double dx = x - cx, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy);
                if (d > 10 || d < 0.5) continue;
                int i = I(x, y);
                double f = (1 - d / 10) * (25 + a.Bass * 40);
                _u[i] += dx / d * f;
                _v[i] += dy / d * f;
                _d[i] += 0.25;
                _t[i] = c.Rng.NextDouble();
            }
        }

        // Remolino suave + flotación.
        double swirl = 6 + a.Mid * 22;
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int i = I(x, y);
            _u[i] += (Math.Sin(y * 0.17 + c.Time * 0.9) + 0.6 * Math.Sin(y * 0.41 - x * 0.07 + c.Time * 1.7)) * swirl * dt;
            _v[i] += (Math.Cos(x * 0.13 - c.Time * 0.7) + 0.6 * Math.Cos(x * 0.33 + y * 0.09 - c.Time * 1.3)) * swirl * 0.5 * dt - Math.Min(_d[i], 1) * 24 * dt;
        }

        Advect(_u, _u2, dt); Advect(_v, _v2, dt);
        Advect(_d, _d2, dt); Advect(_t, _t2, dt);
        (_u, _u2) = (_u2, _u); (_v, _v2) = (_v2, _v);
        (_d, _d2) = (_d2, _d); (_t, _t2) = (_t2, _t);

        Blur(_u, _u2, 0.15); Blur(_v, _v2, 0.15); Blur(_d, _d2, 0.22); Blur(_t, _t2, 0.1);
        double densKeep = Math.Exp(-dt * 0.45), velKeep = Math.Exp(-dt * 0.6);
        for (int i = 0; i < N; i++)
        {
            _d[i] = Math.Min(_d[i] * densKeep, 3);
            _u[i] *= velKeep;
            _v[i] *= velKeep;
        }

        for (int i = 0; i < N; i++)
        {
            double d = Math.Min(1.4, _d[i]);
            // Humo: bordes del color de la paleta, núcleo denso casi blanco.
            Color col = Palette.Lerp(c.Palette.Sample(Math.Clamp(_t[i], 0, 1)), Colors.White, Math.Clamp((d - 0.55) / 0.9, 0, 0.7));
            double s = Math.Clamp(d / 0.9, 0, 1);
            double alpha = s * s * (3 - 2 * s) * 0.8;
            _pixels[i] = (int)((uint)(alpha * 255) << 24 | (uint)col.R << 16 | (uint)col.G << 8 | col.B);
        }
        _bitmap.WritePixels(new Int32Rect(0, 0, W, H), _pixels, W * 4, 0);
    }

    /// <summary>Transporte semilagrangiano: cada celda toma el valor de donde vino el fluido.</summary>
    private void Advect(double[] src, double[] dst, double dt)
    {
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int i = I(x, y);
            double px = Math.Clamp(x - _u[i] * dt, 0, W - 1.001);
            double py = Math.Clamp(y - _v[i] * dt, 0, H - 1.001);
            int x0 = (int)px, y0 = (int)py;
            double fx = px - x0, fy = py - y0;
            double a = src[I(x0, y0)], b = src[I(x0 + 1, y0)];
            double c = src[I(x0, y0 + 1)], d = src[I(x0 + 1, y0 + 1)];
            dst[i] = (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
        }
    }

    private static void Blur(double[] f, double[] tmp, double k)
    {
        Array.Copy(f, tmp, N);
        for (int y = 1; y < H - 1; y++)
        for (int x = 1; x < W - 1; x++)
        {
            int i = y * W + x;
            double avg = (tmp[i - 1] + tmp[i + 1] + tmp[i - W] + tmp[i + W]) * 0.25;
            f[i] += (avg - f[i]) * k;
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        if (Mode == 0)
        {
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, c.Height));
        }
        else if (Mode == 1)
        {
            // Tinta: el humo cae desde arriba como tinta en el agua.
            dc.PushTransform(new ScaleTransform(1, -1, 0, c.Height / 2));
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, c.Height));
            dc.Pop();
        }
        else
        {
            double half = c.Height / 2;
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, half));
            dc.PushTransform(new ScaleTransform(1, -1, 0, half));
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, half));
            dc.Pop();
        }
    }
}
