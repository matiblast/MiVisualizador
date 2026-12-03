using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Uso de CPU, GPU, memoria y red: en una línea o como monitor con barras.</summary>
internal sealed class SystemStatsWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Línea", "Monitor" };

    public override string Id => "stats";
    public override string Name => "Monitor del sistema";
    public override string Group => "Texto e info";
    public override string Subtitle => "CPU, GPU, memoria y red";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(420, 150);

    public override void Update(VisualContext c) => SystemSampler.EnsureStarted();

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 80 || b.Height < 16) return;
        if (Mode == 1) Monitor(dc, c, b); else Line(dc, c, b);
    }

    private static string Pct(float v) => v < 0 ? "—" : $"{v:0} %";

    private static void Line(DrawingContext dc, VisualContext c, Rect b)
    {
        double fs = Math.Clamp(b.Height * 0.38, 9, 28);
        double needed = MeasureLine(c, fs);
        if (needed > b.Width) fs = Math.Max(7, fs * b.Width / needed * 0.98);
        DrawLine(dc, c, b, fs);
    }

    private static double MeasureLine(VisualContext c, double fs)
    {
        double total = 0;
        var parts = LineParts();
        var sep = Paint.Text("|", fs, Paint.Brush(Colors.White), c.PixelsPerDip);
        for (int i = 0; i < parts.Length; i++)
        {
            total += Paint.Text(parts[i].Label + " ", fs, Paint.Brush(Colors.White), c.PixelsPerDip).WidthIncludingTrailingWhitespace;
            total += Paint.Text(parts[i].Value, fs, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold).Width;
            if (i < parts.Length - 1) total += sep.Width + fs * 1.2;
        }
        return total;
    }

    private static (string Label, string Value)[] LineParts()
    {
        string gpu = Pct(SystemSampler.Gpu) + (SystemSampler.GpuTemp >= 0 ? $" {SystemSampler.GpuTemp:0} °C" : "");
        return new (string Label, string Value)[]
        {
            ("CPU", Pct(SystemSampler.Cpu)),
            ("GPU", gpu),
            ("RAM", Pct(SystemSampler.Memory)),
            ("RED", "↓ " + SystemSampler.Rate(SystemSampler.NetDownBps)),
        };
    }

    private static void DrawLine(DrawingContext dc, VisualContext c, Rect b, double fs)
    {
        var parts = LineParts();

        // Se mide primero para alinear a la derecha, como una barra de estado.
        double total = 0;
        var labels = new FormattedText[parts.Length];
        var values = new FormattedText[parts.Length];
        var sep = Paint.Text("|", fs, Paint.Brush(Colors.White, 0.35), c.PixelsPerDip);
        for (int i = 0; i < parts.Length; i++)
        {
            labels[i] = Paint.Text(parts[i].Label + " ", fs, Paint.Brush(Colors.White, 0.75), c.PixelsPerDip);
            values[i] = Paint.Text(parts[i].Value, fs, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold);
            total += labels[i].WidthIncludingTrailingWhitespace + values[i].Width + (i < parts.Length - 1 ? sep.Width + fs * 1.2 : 0);
        }
        double x = Math.Max(b.X, b.Right - total);
        double y = b.Y + (b.Height - values[0].Height) / 2;
        for (int i = 0; i < parts.Length; i++)
        {
            Shadow(dc, labels[i], new Point(x, y));
            x += labels[i].WidthIncludingTrailingWhitespace;
            Shadow(dc, values[i], new Point(x, y));
            x += values[i].Width;
            if (i < parts.Length - 1)
            {
                x += fs * 0.6;
                dc.DrawText(sep, new Point(x, y));
                x += sep.Width + fs * 0.6;
            }
        }
    }

    private static void Monitor(DrawingContext dc, VisualContext c, Rect b)
    {
        var rows = new (string Label, double Fraction, string Value)[]
        {
            ("CPU", SystemSampler.Cpu / 100.0, Pct(SystemSampler.Cpu)),
            ("GPU", SystemSampler.Gpu / 100.0, Pct(SystemSampler.Gpu) + (SystemSampler.GpuTemp >= 0 ? $" · {SystemSampler.GpuTemp:0} °C" : "")),
            ("Memoria", SystemSampler.Memory / 100.0, SystemSampler.MemoryTotalGb > 0
                ? $"{SystemSampler.MemoryUsedGb:0.0} / {SystemSampler.MemoryTotalGb:0} GB · {Pct(SystemSampler.Memory)}" : "—"),
            ("Red", Math.Min(1, SystemSampler.NetDownBps / (10 * 1024 * 1024.0)),
                $"↑ {SystemSampler.Rate(SystemSampler.NetUpBps)}   ↓ {SystemSampler.Rate(SystemSampler.NetDownBps)}"),
        };

        double rowH = b.Height / rows.Length;
        double fs = Math.Clamp(rowH * 0.36, 8, 22);
        for (int i = 0; i < rows.Length; i++)
        {
            double y = b.Y + rowH * i;
            var label = Paint.Text(rows[i].Label, fs, Paint.Brush(Colors.White, 0.85), c.PixelsPerDip, FontWeights.SemiBold);
            var value = Paint.Text(rows[i].Value, fs * 0.9, Paint.Brush(Colors.White, 0.75), c.PixelsPerDip, FontWeights.Normal);
            Shadow(dc, label, new Point(b.X, y));
            Shadow(dc, value, new Point(b.Right - value.Width, y + (label.Height - value.Height) / 2));
            double barY = y + label.Height + rowH * 0.1;
            double barH = Math.Max(2, rowH * 0.1);
            var track = new Rect(b.X, barY, b.Width, barH);
            dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.14), null, track, barH / 2, barH / 2);
            double f = Math.Clamp(rows[i].Fraction, 0, 1);
            if (f > 0)
            {
                Color col = f > 0.85 ? Color.FromRgb(0xFF, 0x5C, 0x5C) : c.Palette.Sample(i / 3.0);
                dc.DrawRoundedRectangle(Paint.Brush(col), null, new Rect(b.X, barY, Math.Max(barH, b.Width * f), barH), barH / 2, barH / 2);
            }
        }
    }

    private static void Shadow(DrawingContext dc, FormattedText t, Point p)
    {
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, t.BuildGeometry(new Point(p.X + 1, p.Y + 1)));
        dc.DrawText(t, p);
    }
}
