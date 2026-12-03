using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>
/// Letra sincronizada de la canción: la línea que suena se ilumina palabra a palabra (karaoke),
/// o se muestran la anterior, la actual y la siguiente, o un desplazamiento suave.
/// </summary>
internal sealed class LyricsWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Karaoke", "Tres líneas", "Desplazamiento" };

    private LyricsService.Result _lyrics = new() { State = LyricsService.State.None };
    private int _index = -1;
    private int _shownIndex = -1;
    private double _fade = 1;      // 0→1 al cambiar de línea
    private double _scroll;        // posición suavizada para el modo desplazamiento
    private double _progress;      // 0..1 dentro de la línea actual

    public override string Id => "lyrics";
    public override string Name => "Letra";
    public override string Group => "Texto e info";
    public override string Subtitle => "Sincronizada, estilo karaoke";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(760, 150);

    public override void Update(VisualContext c)
    {
        MediaControl.EnsureStarted();
        var (pos, dur) = MediaControl.Timeline;
        _lyrics = c.Media == null
            ? new LyricsService.Result { State = LyricsService.State.None }
            : LyricsService.For(c.Media.Title, c.Media.Artist, dur);

        var lines = _lyrics.Lines;
        if (_lyrics.State != LyricsService.State.Found || lines.Count == 0)
        {
            _index = -1;
            return;
        }

        if (_lyrics.Synced)
        {
            const double lead = 0.12; // un pelín antes, para compensar el dibujo
            int i = -1;
            for (int k = 0; k < lines.Count && lines[k].Time <= pos + lead; k++) i = k;
            _index = i;
            if (i >= 0)
            {
                double start = lines[i].Time;
                double end = i + 1 < lines.Count ? lines[i + 1].Time : Math.Max(start + 4, dur);
                // Tiempo de canto estimado: no más que el hueco hasta la siguiente línea, ni más de lo que
                // tarda en cantarse (~0,07 s por letra), para que no se arrastre en pausas largas.
                string txt = lines[i].Text;
                double sing = Math.Min(end - start, Math.Max(0.8, txt.Length * 0.075 + 0.4)) * 0.95;
                _progress = Math.Clamp((pos + lead - start) / Math.Max(0.3, sing), 0, 1);
            }
        }
        else
        {
            // Sin tiempos: se reparte la letra a lo largo de la canción.
            _index = dur > 0 ? Math.Min(lines.Count - 1, (int)(pos / dur * lines.Count)) : 0;
            _progress = 1;
        }

        if (_index != _shownIndex)
        {
            _shownIndex = _index;
            _fade = 0;
        }
        _fade = Math.Min(1, _fade + c.Dt / 0.16);
        double target = _index; // -1 = antes de la primera línea
        _scroll += (target - _scroll) * (1 - Math.Exp(-c.Dt * 8));
        if (Math.Abs(target - _scroll) > 6) _scroll = target;
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 80 || b.Height < 30) return;

        string? message = _lyrics.State switch
        {
            LyricsService.State.None => c.Media == null ? "Nada sonando" : null,
            LyricsService.State.Loading => "Buscando la letra…",
            LyricsService.State.NotFound => "No hay letra para esta canción",
            LyricsService.State.Instrumental => "♪  Instrumental  ♪",
            LyricsService.State.Offline => "Sin conexión para buscar la letra",
            _ => null,
        };
        if (message != null)
        {
            var t = Paint.Text(message, Math.Min(b.Height * 0.2, 22), Paint.Brush(Colors.White, 0.5), c.PixelsPerDip, FontWeights.SemiBold);
            dc.DrawText(t, new Point(b.X + (b.Width - t.Width) / 2, b.Y + (b.Height - t.Height) / 2));
            return;
        }

        var lines = _lyrics.Lines;
        switch (Mode)
        {
            case 1: ThreeLines(dc, c, b, lines); break;
            case 2: Scrolling(dc, c, b, lines); break;
            default: Karaoke(dc, c, b, lines); break;
        }
    }

    private string LineText(System.Collections.Generic.IReadOnlyList<LyricsService.Line> lines, int i) =>
        i < 0 || i >= lines.Count ? "" : lines[i].Text.Length == 0 ? "♪" : lines[i].Text;

    private void Karaoke(DrawingContext dc, VisualContext c, Rect b, System.Collections.Generic.IReadOnlyList<LyricsService.Line> lines)
    {
        string text = _index < 0 ? "♪" : LineText(lines, _index);
        double size = Math.Min(b.Height * 0.3, 54);
        var t = Make(text, size, c, b.Width, FontWeights.Bold);
        // Ajusta el tamaño si con el ancho disponible ocupa más de dos líneas.
        while (t.Height > b.Height * 0.95 && size > 12)
        {
            size *= 0.88;
            t = Make(text, size, c, b.Width, FontWeights.Bold);
        }

        double alpha = Ease(_fade);
        Highlight(t, text, _lyrics.Synced ? _progress : 1, 0.32 * alpha, alpha);

        double rise = (1 - alpha) * size * 0.25;
        var p = new Point(b.X, b.Y + (b.Height - t.Height) / 2 + rise);
        var glow = Make(text, size, c, b.Width, FontWeights.Bold);
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.35 * alpha), null, glow.BuildGeometry(new Point(p.X + 2, p.Y + 2)));
        dc.DrawText(t, p);
    }

    private void ThreeLines(DrawingContext dc, VisualContext c, Rect b, System.Collections.Generic.IReadOnlyList<LyricsService.Line> lines)
    {
        double size = Math.Min(b.Height * 0.26, 40);
        FormattedText prev, cur, next;
        while (true)
        {
            prev = Make(LineText(lines, _index - 1), size * 0.6, c, b.Width, FontWeights.SemiBold);
            cur = Make(_index < 0 ? "♪" : LineText(lines, _index), size, c, b.Width, FontWeights.Bold);
            next = Make(LineText(lines, _index + 1), size * 0.6, c, b.Width, FontWeights.SemiBold);
            if (prev.Height + cur.Height + next.Height + size * 0.3 <= b.Height || size < 10) break;
            size *= 0.9;
        }

        double alpha = Ease(_fade);
        prev.SetForegroundBrush(Paint.Brush(Colors.White, 0.35));
        next.SetForegroundBrush(Paint.Brush(Colors.White, 0.45));
        string curText = _index < 0 ? "♪" : LineText(lines, _index);
        Highlight(cur, curText, _lyrics.Synced ? _progress : 1, 0.35 * alpha + 0.2, alpha);

        double total = prev.Height + cur.Height + next.Height + size * 0.3;
        double y = b.Y + (b.Height - total) / 2;
        dc.DrawText(prev, new Point(b.X, y));
        y += prev.Height + size * 0.15;
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.35), null, cur.BuildGeometry(new Point(b.X + 2, y + 2)));
        dc.DrawText(cur, new Point(b.X, y));
        y += cur.Height + size * 0.15;
        dc.DrawText(next, new Point(b.X, y));
    }

    private void Scrolling(DrawingContext dc, VisualContext c, Rect b, System.Collections.Generic.IReadOnlyList<LyricsService.Line> lines)
    {
        double size = Math.Min(b.Height * 0.18, 34);
        double lineH = size * 1.45;
        double centerY = b.Y + b.Height / 2;
        dc.PushClip(new RectangleGeometry(b));
        int first = Math.Max(-1, (int)Math.Floor(_scroll - b.Height / lineH / 2) - 1);
        int last = Math.Min(lines.Count - 1, (int)Math.Ceiling(_scroll + b.Height / lineH / 2) + 1);
        for (int i = first; i <= last; i++)
        {
            double y = centerY + (i - _scroll) * lineH;
            double dist = Math.Abs(i - _scroll);
            bool current = i == _index;
            double alpha = current ? 1 : Math.Max(0.12, 0.5 - dist * 0.12);
            string text = i < 0 ? "♪" : LineText(lines, i);
            var t = Paint.Text(text, current ? size : size * 0.78, Paint.Brush(Colors.White, alpha), c.PixelsPerDip,
                current ? FontWeights.Bold : FontWeights.SemiBold, maxWidth: b.Width);
            dc.DrawText(t, new Point(b.X, y - t.Height / 2));
        }
        dc.Pop();
    }

    private static FormattedText Make(string text, double size, VisualContext c, double maxWidth, FontWeight weight)
    {
        var t = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            Math.Max(1, size), Brushes.White, c.PixelsPerDip)
        {
            MaxTextWidth = Math.Max(10, maxWidth),
            MaxLineCount = 3,
            Trimming = TextTrimming.WordEllipsis,
        };
        return t;
    }

    /// <summary>Cuántas letras iluminar, avanzando palabra a palabra.</summary>
    /// <summary>
    /// Ilumina la línea letra a letra de forma continua: las ya cantadas a tope, la letra actual a medias
    /// y un pequeño degradado en las dos siguientes, para que avance fluido en vez de a saltos.
    /// </summary>
    private static void Highlight(FormattedText t, string text, double progress, double dim, double bright)
    {
        t.SetForegroundBrush(Paint.Brush(Colors.White, dim));
        if (text.Length == 0) return;
        double pos = Math.Clamp(progress, 0, 1) * text.Length;
        int full = (int)Math.Floor(pos);
        if (full > 0) t.SetForegroundBrush(Paint.Brush(Colors.White, bright), 0, Math.Min(full, text.Length));
        for (int k = 0; k < 3 && full + k < text.Length; k++)
        {
            double f = Math.Clamp(pos - full - k + 1, 0, 1) * (1 - k / 3.0);
            if (k == 0) f = pos - full;
            if (f <= 0.01) continue;
            t.SetForegroundBrush(Paint.Brush(Colors.White, dim + (bright - dim) * f), full + k, 1);
        }
    }

    private static int LitChars(string text, double progress)
    {
        if (progress >= 1) return text.Length;
        int target = (int)Math.Round(text.Length * progress);
        int end = text.IndexOf(' ', Math.Min(text.Length - 1, Math.Max(0, target)));
        return end < 0 ? text.Length : end;
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
}
