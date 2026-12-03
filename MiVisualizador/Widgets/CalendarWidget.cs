using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Calendario del mes con el día de hoy marcado.</summary>
internal sealed class CalendarWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Semana desde el lunes", "Semana desde el domingo", "Compacto" };
    private static readonly CultureInfo Es = new("es-ES");

    public override string Id => "calendar";
    public override string Name => "Calendario";
    public override string Group => "Texto e info";
    public override string Subtitle => "Semanas desde el lunes";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(300, 270);

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 120 || b.Height < 100) return;
        var today = DateTime.Today;
        bool sundayFirst = Mode == 1;
        bool compact = Mode == 2;

        double s = Math.Clamp(Math.Min(b.Width / 300, b.Height / 270), 0.4, 3);
        string month = today.ToString("MMMM 'de' yyyy", Es);
        var head = Paint.Text(month, (compact ? 15 : 20) * s, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold);
        var shadow = head.BuildGeometry(new Point(b.X + 1.2 * s, b.Y + 1.2 * s));
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, shadow);
        dc.DrawText(head, new Point(b.X, b.Y));

        string[] names = sundayFirst
            ? new[] { "D", "L", "M", "X", "J", "V", "S" }
            : new[] { "L", "M", "X", "J", "V", "S", "D" };

        double top = b.Y + head.Height + 12 * s;
        double cellW = b.Width / 7;
        double rows = 7; // cabecera + hasta 6 semanas
        double cellH = (b.Bottom - top) / rows;
        double fs = Math.Min(cellH * 0.5, cellW * 0.42) * (compact ? 0.85 : 1);

        for (int i = 0; i < 7; i++)
        {
            var t = Paint.Text(names[i], fs * 0.85, Paint.Brush(Colors.White, 0.55), c.PixelsPerDip, FontWeights.SemiBold);
            dc.DrawText(t, new Point(b.X + cellW * i + (cellW - t.Width) / 2, top + (cellH - t.Height) / 2));
        }

        var first = new DateTime(today.Year, today.Month, 1);
        int offset = sundayFirst ? (int)first.DayOfWeek : ((int)first.DayOfWeek + 6) % 7;
        int days = DateTime.DaysInMonth(today.Year, today.Month);

        for (int d = 1; d <= days; d++)
        {
            int idx = offset + d - 1;
            int col = idx % 7, row = idx / 7 + 1;
            var center = new Point(b.X + cellW * col + cellW / 2, top + cellH * row + cellH / 2);
            var date = new DateTime(today.Year, today.Month, d);
            bool weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            bool isToday = d == today.Day;

            if (isToday)
            {
                double r = Math.Min(cellW, cellH) * 0.46;
                dc.DrawEllipse(Paint.Brush(c.Palette[1], 0.3), null, center, r * 1.35, r * 1.35);
                dc.DrawEllipse(Paint.Brush(c.Palette[1]), null, center, r, r);
            }

            double alpha = isToday ? 1 : weekend ? 0.5 : 0.88;
            var t = Paint.Text(d.ToString(), fs, Paint.Brush(Colors.White, alpha), c.PixelsPerDip,
                isToday ? FontWeights.Bold : FontWeights.Normal);
            dc.DrawText(t, new Point(center.X - t.Width / 2, center.Y - t.Height / 2));
        }
    }
}
