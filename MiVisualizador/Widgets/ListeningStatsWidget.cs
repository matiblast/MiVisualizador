using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Cuánto has escuchado hoy y esta semana, tu racha de días y tus artistas más escuchados.</summary>
internal sealed class ListeningStatsWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Completo", "Compacto" };
    private static readonly string[] DayNames = { "L", "M", "X", "J", "V", "S", "D" };

    private ListeningTracker.Summary? _summary;
    private double _refresh;

    public override string Id => "liststats";
    public override string Name => "Estadísticas de escucha";
    public override string Group => "Texto e info";
    public override string Subtitle => "Hoy, semana y racha";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(340, 230);

    public override void Update(VisualContext c)
    {
        ListeningTracker.EnsureStarted();
        _refresh -= c.Dt;
        if (_summary == null || _refresh <= 0)
        {
            _summary = ListeningTracker.Summarize();
            _refresh = 2;
        }
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 120 || b.Height < 40) return;
        var s = _summary ?? ListeningTracker.Summarize();
        double k = Math.Clamp(Math.Min(b.Width / 340, b.Height / (Mode == 1 ? 70 : 230)), 0.45, 3);

        var big = Paint.Text(ListeningTracker.Minutes(s.TodaySeconds), 30 * k, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold);
        var label = Paint.Text("escuchado hoy", 12 * k, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip);
        Shadow(dc, big, new Point(b.X, b.Y));
        dc.DrawText(label, new Point(b.X + big.Width + 8 * k, b.Y + big.Height - label.Height - 5 * k));

        string streak = s.Streak == 1 ? "racha de 1 día" : $"racha de {s.Streak} días";
        string songs = s.TodaySongs == 1 ? "1 canción hoy" : $"{s.TodaySongs} canciones hoy";
        var sub = Paint.Text($"{ListeningTracker.Minutes(s.WeekSeconds)} esta semana · {streak} · {songs}",
            11.5 * k, Paint.Brush(Colors.White, 0.75), c.PixelsPerDip, maxWidth: b.Width);
        double y = b.Y + big.Height;
        dc.DrawText(sub, new Point(b.X, y));
        y += sub.Height + 12 * k;
        if (Mode == 1 || y > b.Bottom - 30 * k) return;

        // Barras de la semana (de lunes a domingo).
        double chartH = Math.Min(54 * k, (b.Bottom - y) * 0.4);
        double max = Math.Max(600, Max(s.WeekDays));
        double slot = b.Width / 7;
        int todayIdx = ((int)DateTime.Today.DayOfWeek + 6) % 7;
        for (int i = 0; i < 7; i++)
        {
            double f = s.WeekDays[i] / max;
            double bh = Math.Max(3 * k, chartH * f);
            double bw = slot * 0.55;
            double x = b.X + slot * i + (slot - bw) / 2;
            Color col = i == todayIdx ? c.Palette[1] : Colors.White;
            dc.DrawRoundedRectangle(Paint.Brush(col, i == todayIdx ? 0.95 : 0.3), null, new Rect(x, y + chartH - bh, bw, bh), 3 * k, 3 * k);
            var d = Paint.Text(DayNames[i], 10 * k, Paint.Brush(Colors.White, i == todayIdx ? 0.95 : 0.5), c.PixelsPerDip, FontWeights.SemiBold);
            dc.DrawText(d, new Point(b.X + slot * i + (slot - d.Width) / 2, y + chartH + 3 * k));
        }
        y += chartH + 20 * k;

        // Artistas más escuchados esta semana.
        if (s.TopArtists.Count == 0)
        {
            var none = Paint.Text("Pon música y aquí aparecen tus artistas de la semana", 11 * k, Paint.Brush(Colors.White, 0.45), c.PixelsPerDip, maxWidth: b.Width);
            if (y + none.Height <= b.Bottom) dc.DrawText(none, new Point(b.X, y));
            return;
        }
        int rank = 1;
        foreach (var (artist, sec) in s.TopArtists)
        {
            var n = Paint.Text($"{rank}", 11 * k, Paint.Brush(c.Palette[0]), c.PixelsPerDip, FontWeights.Bold);
            var mins = Paint.Text(ListeningTracker.Minutes(sec), 11 * k, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip);
            var name = Paint.Text(artist, 12 * k, Paint.Brush(Colors.White, 0.92), c.PixelsPerDip, FontWeights.SemiBold,
                maxWidth: Math.Max(20, b.Width - mins.Width - 30 * k));
            if (y + name.Height > b.Bottom) break;
            dc.DrawText(n, new Point(b.X, y + (name.Height - n.Height) / 2));
            Shadow(dc, name, new Point(b.X + 18 * k, y));
            dc.DrawText(mins, new Point(b.Right - mins.Width, y + (name.Height - mins.Height) / 2));
            y += name.Height + 5 * k;
            rank++;
        }
    }

    private static double Max(double[] a)
    {
        double m = 0;
        foreach (double v in a) m = Math.Max(m, v);
        return m;
    }

    private static void Shadow(DrawingContext dc, FormattedText t, Point p)
    {
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, t.BuildGeometry(new Point(p.X + 1.2, p.Y + 1.2)));
        dc.DrawText(t, p);
    }
}
