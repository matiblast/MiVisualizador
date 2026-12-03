using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Osciloscopio: forma de onda en vivo con brillo y estela.</summary>
internal sealed class ScopeEffect : Effect
{
    private const int Span = 600;     // muestras visibles
    private const int Trail = 6;      // trazos de estela
    private const int Step = 2;

    private readonly Queue<float[]> _history = new();
    private readonly Point[] _pts = new Point[Span / Step + 1];
    private double _gain = 2;

    private static readonly string[] ModeNames = { "Línea", "Espejo", "Circular" };
    public override string[] Modes => ModeNames;
    private readonly Point[] _mirror = new Point[(Span / Step + 1) * 2];

    public override void Update(VisualContext c)
    {
        var wave = c.Audio.Wave;
        // Disparador: busca un cruce por cero ascendente para que la onda no "baile".
        int start = 0;
        double bestSlope = 0;
        int limit = wave.Length - Span - 1;
        for (int i = 0; i < limit && i < 400; i++)
        {
            if (wave[i] <= 0 && wave[i + 1] > 0 && wave[i + 1] - wave[i] > bestSlope)
            {
                bestSlope = wave[i + 1] - wave[i];
                start = i;
            }
        }

        var snap = _history.Count >= Trail ? _history.Dequeue() : new float[Span];
        Array.Copy(wave, start, snap, 0, Span);
        _history.Enqueue(snap);

        float peak = 0;
        foreach (float s in snap) peak = Math.Max(peak, Math.Abs(s));
        double target = 0.9 / Math.Max(peak, 0.12);
        _gain += (target - _gain) * (1 - Math.Exp(-c.Dt * 3));
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double w = c.Width, h = c.Height, mid = h / 2, amp = h * 0.42;
        if (Mode == 1) { RenderMirror(dc, c, w, h); return; }
        if (Mode == 2) { RenderCircle(dc, c, w, h); return; }
        dc.DrawLine(Paint.Pen(Colors.White, 0.08, 1), new Point(0, mid), new Point(w, mid));

        int k = 0, count = _history.Count;
        foreach (var snap in _history)
        {
            k++;
            bool newest = k == count;
            double fade = (double)k / count;
            int n = 0;
            for (int i = 0; i <= Span - Step; i += Step)
            {
                double x = w * i / (Span - Step);
                double y = mid - Math.Clamp(snap[i] * _gain, -1.1, 1.1) * amp;
                _pts[n++] = new Point(x, y);
            }
            var geo = Paint.Poly(_pts, n, closed: false, filled: false);
            Color col = c.Palette.Sample(newest ? 0.15 : 0.4 + 0.6 * (1 - fade));

            if (newest)
            {
                dc.DrawGeometry(null, Paint.Pen(col, 0.07, 16), geo);
                dc.DrawGeometry(null, Paint.Pen(col, 0.18, 7), geo);
                dc.DrawGeometry(null, Paint.Pen(Palette.Lerp(col, Colors.White, 0.55), 1, 2), geo);
            }
            else
            {
                dc.DrawGeometry(null, Paint.Pen(col, 0.12 * fade, 2.5), geo);
            }
        }
    }

    private float[]? Newest()
    {
        float[]? last = null;
        foreach (var s in _history) last = s;
        return last;
    }

    private void RenderMirror(DrawingContext dc, VisualContext c, double w, double h)
    {
        var snap = Newest();
        if (snap == null) return;
        double mid = h / 2, amp = h * 0.45;
        int n = 0;
        for (int i = 0; i <= Span - Step; i += Step)
        {
            double v = Math.Min(1.1, Math.Abs(snap[i] * _gain));
            _mirror[n++] = new Point(w * i / (Span - Step), mid - v * amp);
        }
        int top = n;
        for (int k = top - 1; k >= 0; k--)
            _mirror[n++] = new Point(_mirror[k].X, mid + (mid - _mirror[k].Y));
        var geo = Paint.Poly(_mirror, n, closed: true, filled: true);
        var fill = new LinearGradientBrush(c.Palette.ToGradient(0.55), new Point(0, 0), new Point(1, 0));
        fill.Freeze();
        dc.DrawGeometry(fill, Paint.Pen(c.Palette[1], 0.15, 8), geo);
        dc.DrawGeometry(null, Paint.Pen(Palette.Lerp(c.Palette[0], Colors.White, 0.5), 0.9, 1.5), geo);
    }

    private void RenderCircle(DrawingContext dc, VisualContext c, double w, double h)
    {
        var snap = Newest();
        if (snap == null) return;
        var center = new Point(w / 2, h / 2);
        double r = Math.Min(w, h) * 0.3, amp = Math.Min(w, h) * 0.16;
        int n = 0;
        for (int i = 0; i <= Span - Step; i += Step)
        {
            double ang = 2 * Math.PI * i / (Span - Step) - Math.PI / 2;
            double rr = r + Math.Clamp(snap[i] * _gain, -1.1, 1.1) * amp;
            _pts[n++] = new Point(center.X + Math.Cos(ang) * rr, center.Y + Math.Sin(ang) * rr);
        }
        var geo = Paint.Poly(_pts, n, closed: true, filled: false);
        Color col = c.Palette.Sample(0.2 + c.Audio.Bass * 0.6);
        dc.DrawEllipse(null, Paint.Pen(c.Palette[2], 0.15, 1), center, r, r);
        dc.DrawGeometry(null, Paint.Pen(col, 0.1, 14), geo);
        dc.DrawGeometry(null, Paint.Pen(col, 0.25, 6), geo);
        dc.DrawGeometry(null, Paint.Pen(Palette.Lerp(col, Colors.White, 0.5), 1, 2), geo);
    }
}
