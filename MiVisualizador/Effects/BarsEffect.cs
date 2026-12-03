using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Barras con gradiente, halo, tapas flotantes y reflejo.</summary>
internal sealed class BarsEffect : Effect
{
    private static readonly string[] ModeNames = { "Clásico", "Espejo", "Bloques", "Línea" };
    public override string[] Modes => ModeNames;
    public override EdgeFade Fade => Mode == 1 ? EdgeFade.Soft : EdgeFade.Bars;

    private Brush? _brush;
    private Brush? _reflectionMask;
    private Palette? _brushPalette;
    private Size _brushSize;
    private readonly Point[] _line = new Point[AudioFrame.BarCount + 2];

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double w = c.Width, h = c.Height;
        EnsureBrushes(c, w, h);
        switch (Mode)
        {
            case 1: RenderMirror(dc, c, w, h); return;
            case 2: RenderBlocks(dc, c, w, h); return;
            case 3: RenderLine(dc, c, w, h); return;
        }

        var a = c.Audio;
        int n = AudioFrame.BarCount;
        double slot = w / n;
        double gap = Math.Max(1, slot * 0.3);
        double barW = Math.Max(1, slot - gap);
        double radius = Math.Min(barW / 2, 5);
        double baseY = h * 0.80;
        double maxH = baseY - 6;
        double minH = Math.Min(barW, 4);
        double reflH = h - baseY - 2;

        dc.PushOpacity(0.16);
        for (int i = 0; i < n; i++)
        {
            double bh = Math.Max(minH, a.Bars[i] * maxH);
            double x = i * slot + gap / 2;
            dc.DrawRoundedRectangle(_brush, null, new Rect(x - 3, baseY - bh - 3, barW + 6, bh + 3), radius + 3, radius + 3);
        }
        dc.Pop();

        var cap = Paint.Brush(Colors.White, 0.85);
        for (int i = 0; i < n; i++)
        {
            double bh = Math.Max(minH, a.Bars[i] * maxH);
            double x = i * slot + gap / 2;
            dc.DrawRoundedRectangle(_brush, null, new Rect(x, baseY - bh, barW, bh), radius, radius);
            if (a.Peaks[i] > 0.02)
                dc.DrawRoundedRectangle(cap, null, new Rect(x, baseY - a.Peaks[i] * maxH - 5, barW, 2.5), 1.25, 1.25);
        }

        if (reflH > 2)
        {
            dc.PushOpacityMask(_reflectionMask);
            dc.PushOpacity(0.45);
            for (int i = 0; i < n; i++)
            {
                double bh = Math.Min(reflH, Math.Max(minH, a.Bars[i] * maxH) * 0.4);
                double x = i * slot + gap / 2;
                dc.DrawRoundedRectangle(_brush, null, new Rect(x, baseY + 2, barW, bh), radius, radius);
            }
            dc.Pop();
            dc.Pop();
        }
    }

    private void RenderMirror(DrawingContext dc, VisualContext c, double w, double h)
    {
        var a = c.Audio;
        int n = AudioFrame.BarCount;
        double slot = w / n, gap = Math.Max(1, slot * 0.3), barW = Math.Max(1, slot - gap);
        double mid = h / 2, maxH = h * 0.46, r = Math.Min(barW / 2, 5);
        dc.PushOpacity(0.18);
        for (int i = 0; i < n; i++)
        {
            double bh = Math.Max(2, a.Bars[i] * maxH);
            dc.DrawRoundedRectangle(_brush, null, new Rect(i * slot + gap / 2 - 3, mid - bh - 3, barW + 6, bh * 2 + 6), r + 3, r + 3);
        }
        dc.Pop();
        for (int i = 0; i < n; i++)
        {
            double bh = Math.Max(2, a.Bars[i] * maxH);
            dc.DrawRoundedRectangle(_brush, null, new Rect(i * slot + gap / 2, mid - bh, barW, bh * 2), r, r);
        }
    }

    private void RenderBlocks(DrawingContext dc, VisualContext c, double w, double h)
    {
        var a = c.Audio;
        int n = AudioFrame.BarCount / 2;
        double slot = w / n, gap = Math.Max(2, slot * 0.22), barW = Math.Max(1, slot - gap);
        double baseY = h * 0.96;
        double seg = Math.Max(3, Math.Min(barW * 0.45, h / 22));
        double segGap = Math.Max(1.5, seg * 0.4);
        int total = (int)((baseY - 4) / (seg + segGap));
        for (int i = 0; i < n; i++)
        {
            double v = Math.Max(a.Bars[i * 2], a.Bars[i * 2 + 1]);
            int lit = (int)Math.Round(v * total);
            double x = i * slot + gap / 2;
            Color col = c.Palette.Sample((double)i / (n - 1));
            for (int k = 0; k < total; k++)
            {
                double y = baseY - (k + 1) * (seg + segGap) + segGap;
                bool on = k < lit;
                if (!on && k > lit + 1) break;
                dc.DrawRoundedRectangle(Paint.Brush(col, on ? 0.95 : 0.12), null, new Rect(x, y, barW, seg), 1.5, 1.5);
            }
            double py = a.Peaks[i * 2] * total;
            int pk = (int)Math.Round(py);
            if (pk > lit && pk < total)
                dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.85), null,
                    new Rect(x, baseY - (pk + 1) * (seg + segGap) + segGap, barW, seg), 1.5, 1.5);
        }
    }

    private void RenderLine(DrawingContext dc, VisualContext c, double w, double h)
    {
        var a = c.Audio;
        int n = AudioFrame.BarCount;
        double baseY = h * 0.94, maxH = baseY - 8;
        for (int i = 0; i < n; i++)
            _line[i] = new Point(w * i / (n - 1), baseY - Math.Max(1, a.Bars[i] * maxH));
        _line[n] = new Point(w, baseY);
        _line[n + 1] = new Point(0, baseY);
        dc.PushOpacity(0.28);
        dc.DrawGeometry(_brush, null, Paint.Poly(_line, n + 2, closed: true, filled: true));
        dc.Pop();
        var stroke = Paint.Poly(_line, n, closed: false, filled: false);
        var glowPen = new Pen(_brush, 9) { LineJoin = PenLineJoin.Round };
        glowPen.Freeze();
        dc.PushOpacity(0.2);
        dc.DrawGeometry(null, glowPen, stroke);
        dc.Pop();
        var pen = new Pen(_brush, 2.5) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        dc.DrawGeometry(null, pen, stroke);
    }

    private void EnsureBrushes(VisualContext c, double w, double h)
    {
        if (_brush != null && _brushSize == new Size(w, h) && ReferenceEquals(_brushPalette, c.Palette)) return;
        _brushSize = new Size(w, h);
        _brushPalette = c.Palette;
        _brush = Paint.Freeze(new LinearGradientBrush(c.Palette.ToGradient(), new Point(0, 0), new Point(w, 0))
        {
            MappingMode = BrushMappingMode.Absolute,
        });
        double baseY = h * 0.80;
        _reflectionMask = Paint.Freeze(new LinearGradientBrush(
            new GradientStopCollection { new(Colors.Black, 0), new(Colors.Transparent, 1) },
            new Point(0, baseY), new Point(0, h)) { MappingMode = BrushMappingMode.Absolute });
    }
}
