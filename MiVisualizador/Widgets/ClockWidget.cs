using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Reloj con cinco estilos: digital, apilado, mínimo, analógico y en palabras.</summary>
internal sealed class ClockWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Digital", "Apilado", "Minimal", "Analógico", "En palabras" };
    private static readonly CultureInfo Es = new("es-ES");
    private static readonly string[] Hours =
        { "doce", "una", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once", "doce" };

    public override string Id => "clock";
    public override string Name => "Reloj";
    public override string Group => "Texto e info";
    public override string Subtitle => "Cinco estilos";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(360, 170);

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 60 || b.Height < 40) return;
        var now = DateTime.Now;
        switch (Mode)
        {
            case 1: Stacked(dc, c, b, now); break;
            case 2: Minimal(dc, c, b, now); break;
            case 3: Analog(dc, c, b, now); break;
            case 4: Words(dc, c, b, now); break;
            default: Digital(dc, c, b, now); break;
        }
    }

    private static void Text(DrawingContext dc, FormattedText t, Point p, double shadow = 1.5)
    {
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.4), null, t.BuildGeometry(new Point(p.X + shadow, p.Y + shadow)));
        dc.DrawText(t, p);
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Es) + s[1..];

    private static void Digital(DrawingContext dc, VisualContext c, Rect b, DateTime now)
    {
        double size = Math.Min(b.Height * 0.62, b.Width / 3.2);
        var time = Paint.Text(now.ToString("H:mm"), size, Paint.Brush(Colors.White, 0.95), c.PixelsPerDip, FontWeights.Light, "Segoe UI Light");
        var date = Paint.Text(Cap(now.ToString("dddd, d 'de' MMMM", Es)), size * 0.2, Paint.Brush(Colors.White, 0.7), c.PixelsPerDip, FontWeights.Normal);
        double total = time.Height * 0.88 + date.Height;
        double y = b.Y + (b.Height - total) / 2;
        Text(dc, time, new Point(b.X + (b.Width - time.Width) / 2, y));
        Text(dc, date, new Point(b.X + (b.Width - date.Width) / 2, y + time.Height * 0.88), 1);
    }

    private static void Stacked(DrawingContext dc, VisualContext c, Rect b, DateTime now)
    {
        double size = Math.Min(b.Height * 0.46, b.Width / 1.6);
        var h = Paint.Text(now.ToString("HH"), size, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Black);
        var m = Paint.Text(now.ToString("mm"), size, Paint.Brush(c.Palette[1]), c.PixelsPerDip, FontWeights.Black);
        double lh = size * 0.92;
        double y = b.Y + (b.Height - lh * 2) / 2 - size * 0.08;
        Text(dc, h, new Point(b.X + (b.Width - h.Width) / 2, y), 2);
        Text(dc, m, new Point(b.X + (b.Width - m.Width) / 2, y + lh), 2);
    }

    private static void Minimal(DrawingContext dc, VisualContext c, Rect b, DateTime now)
    {
        double size = Math.Min(b.Height * 0.4, b.Width / 4);
        var t = Paint.Text(now.ToString("HH:mm"), size, Paint.Brush(Colors.White, 0.9), c.PixelsPerDip, FontWeights.Thin, "Segoe UI");
        double x = b.X + (b.Width - t.Width) / 2, y = b.Y + (b.Height - t.Height) / 2 - size * 0.1;
        Text(dc, t, new Point(x, y), 1);
        // Línea fina que avanza con los segundos.
        double f = (now.Second + now.Millisecond / 1000.0) / 60;
        double ly = y + t.Height + 2;
        dc.DrawRectangle(Paint.Brush(Colors.White, 0.15), null, new Rect(x, ly, t.Width, 1.5));
        dc.DrawRectangle(Paint.Brush(c.Palette[0], 0.9), null, new Rect(x, ly, t.Width * f, 1.5));
    }

    private static void Analog(DrawingContext dc, VisualContext c, Rect b, DateTime now)
    {
        double r = Math.Min(b.Width, b.Height) / 2 - 4;
        var ctr = new Point(b.X + b.Width / 2, b.Y + b.Height / 2);
        var face = new RadialGradientBrush(Color.FromArgb(0x70, 0x1A, 0x18, 0x28), Color.FromArgb(0x30, 0x0A, 0x0A, 0x12));
        face.Freeze();
        dc.DrawEllipse(face, Paint.Pen(Colors.White, 0.25, 1.2), ctr, r, r);
        for (int i = 0; i < 60; i++)
        {
            double a = i * Math.PI / 30;
            bool hour = i % 5 == 0;
            var dir = new Vector(Math.Sin(a), -Math.Cos(a));
            dc.DrawLine(Paint.Pen(Colors.White, hour ? 0.85 : 0.3, hour ? 2.2 : 1), ctr + dir * r * (hour ? 0.82 : 0.88), ctr + dir * r * 0.94);
        }
        double sec = now.Second + now.Millisecond / 1000.0;
        double min = now.Minute + sec / 60;
        double hr = now.Hour % 12 + min / 60;
        Hand(dc, ctr, hr / 12, r * 0.5, Paint.Pen(Colors.White, 1, Math.Max(3, r * 0.05)));
        Hand(dc, ctr, min / 60, r * 0.76, Paint.Pen(Colors.White, 0.95, Math.Max(2, r * 0.03)));
        Hand(dc, ctr, sec / 60, r * 0.84, Paint.Pen(c.Palette[3], 1, 1.4));
        dc.DrawEllipse(Paint.Brush(c.Palette[3]), null, ctr, Math.Max(3, r * 0.04), Math.Max(3, r * 0.04));
    }

    private static void Hand(DrawingContext dc, Point ctr, double turn, double len, Pen pen)
    {
        double a = turn * Math.PI * 2;
        var dir = new Vector(Math.Sin(a), -Math.Cos(a));
        dc.DrawLine(pen, ctr - dir * len * 0.12, ctr + dir * len);
    }

    private static void Words(DrawingContext dc, VisualContext c, Rect b, DateTime now)
    {
        int m5 = (int)Math.Round(now.Minute / 5.0) * 5;
        int h = now.Hour % 12;
        if (m5 > 30) h = (h + 1) % 12;
        if (m5 == 60) m5 = 0;
        string hourWord = Hours[h == 0 ? 12 : h];
        string lead = hourWord == "una" ? "Es la" : "Son las";
        string tail = m5 switch
        {
            0 => "en punto",
            5 => "y cinco",
            10 => "y diez",
            15 => "y cuarto",
            20 => "y veinte",
            25 => "y veinticinco",
            30 => "y media",
            35 => "menos veinticinco",
            40 => "menos veinte",
            45 => "menos cuarto",
            50 => "menos diez",
            _ => "menos cinco",
        };

        double size = Math.Min(b.Height * 0.34, b.Width / 6.5);
        var tLead = Paint.Text(lead, size * 0.45, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip, FontWeights.Normal);
        var tHour = Paint.Text(hourWord, size, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold);
        var tTail = Paint.Text(tail, size * 0.6, Paint.Brush(c.Palette[1]), c.PixelsPerDip, FontWeights.SemiBold);
        double total = tLead.Height + tHour.Height * 0.9 + tTail.Height;
        double y = b.Y + (b.Height - total) / 2;
        Text(dc, tLead, new Point(b.X, y), 1);
        Text(dc, tHour, new Point(b.X, y + tLead.Height), 2);
        Text(dc, tTail, new Point(b.X, y + tLead.Height + tHour.Height * 0.9), 1.5);
    }
}
