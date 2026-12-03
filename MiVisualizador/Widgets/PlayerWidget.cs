using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>
/// Tarjeta de la canción: portada, título, artista, barra de progreso con tiempos y
/// botones anterior / reproducir-pausa / siguiente que controlan la app que suena.
/// </summary>
internal sealed class PlayerWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Sobre el fondo", "Tarjeta de cristal", "Recientes" };

    private readonly List<(string Title, string Artist, BitmapSource? Art)> _recent = new();
    private string? _lastKey;
    private Rect _prevHit, _playHit, _nextHit, _barHit;

    public override string Id => "nowplaying";
    public override string Name => "Now playing";
    public override string Group => "Texto e info";
    public override string Subtitle => "Con botones";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(680, 150);
    public override bool Interactive => true;

    public override void Update(VisualContext c)
    {
        MediaControl.EnsureStarted();
        if (c.Media == null) return;
        string key = c.Media.Title + "\u0001" + c.Media.Artist;
        if (key == _lastKey) return;
        // Guarda la canción anterior en "Recientes".
        if (_lastKey != null && _current.Title.Length > 0)
        {
            _recent.RemoveAll(r => r.Title == _current.Title && r.Artist == _current.Artist);
            _recent.Insert(0, _current);
            if (_recent.Count > 3) _recent.RemoveAt(3);
        }
        _lastKey = key;
        _current = (c.Media.Title, c.Media.Artist, c.Art);
    }

    private (string Title, string Artist, BitmapSource? Art) _current = ("", "", null);

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 120 || b.Height < 50) return;
        if (_current.Art == null && c.Art != null) _current.Art = c.Art;

        double s = Math.Clamp(b.Height / 150.0, 0.5, 3);
        double pad = (Mode == 1 ? 16 : 8) * s;

        if (Mode == 1)
        {
            var card = new Rect(b.X + 1, b.Y + 1, b.Width - 2, b.Height - 2);
            var bg = new LinearGradientBrush(Color.FromArgb(0xB8, 0x16, 0x14, 0x22), Color.FromArgb(0x96, 0x0C, 0x0B, 0x14), 90);
            bg.Freeze();
            dc.DrawRoundedRectangle(bg, Paint.Pen(Colors.White, 0.14, 1), card, 16 * s, 16 * s);
        }

        // Portada con brillo que late con el bajo.
        double art = Math.Min(b.Height - pad * 2, 130 * s);
        var artRect = new Rect(b.X + pad, b.Y + (b.Height - art) / 2, art, art);
        double glow = c.Audio.BeatPulse * 0.45 + c.Audio.Bass * 0.15;
        if (glow > 0.02)
        {
            var g = new RadialGradientBrush(Palette.WithAlpha(c.Palette[2], glow), Colors.Transparent);
            g.Freeze();
            dc.DrawEllipse(g, null, new Point(artRect.X + art / 2, artRect.Y + art / 2), art * 0.9, art * 0.9);
        }
        DrawCover(dc, c, c.Art, artRect, 8 * s);

        double recentW = Mode == 2 && b.Width > 520 * s ? Math.Min(220 * s, b.Width * 0.32) : 0;
        double x = artRect.Right + 16 * s;
        double right = b.Right - pad - (recentW > 0 ? recentW + 16 * s : 0);
        double w = Math.Max(40, right - x);

        bool hasSong = c.Media != null;
        string title = hasSong ? c.Media!.Title : "Nada sonando";
        string artist = hasSong ? c.Media!.Artist : "Pon música en cualquier app";

        var tTitle = Paint.Text(title, 19 * s, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold, maxWidth: w);
        var tArtist = Paint.Text(artist, 13.5 * s, Paint.Brush(Colors.White, 0.68), c.PixelsPerDip, maxWidth: w);
        double y = artRect.Y + 4 * s;
        Shadowed(dc, tTitle, new Point(x, y), s);
        dc.DrawText(tArtist, new Point(x, y + tTitle.Height + 1 * s));

        // Barra de progreso.
        var (pos, dur) = MediaControl.Timeline;
        double barY = y + tTitle.Height + tArtist.Height + 14 * s;
        double barH = Math.Max(3, 4 * s);
        var track = new Rect(x, barY, w, barH);
        _barHit = new Rect(track.X - b.X, track.Y - b.Y - 6 * s, track.Width, track.Height + 12 * s);
        dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.16), null, track, barH / 2, barH / 2);
        if (dur > 0)
        {
            double f = pos / dur;
            var fill = new LinearGradientBrush(c.Palette[2], c.Palette[1], 0);
            fill.Freeze();
            var done = new Rect(x, barY, Math.Max(barH, w * f), barH);
            dc.DrawRoundedRectangle(fill, null, done, barH / 2, barH / 2);
            dc.DrawEllipse(Paint.Brush(Colors.White), null, new Point(done.Right, barY + barH / 2), barH * 1.2, barH * 1.2);
        }
        var tPos = Paint.Text(MediaControl.Format(pos), 10.5 * s, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip);
        var tDur = Paint.Text(MediaControl.Format(dur), 10.5 * s, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip);
        double timeY = barY + barH + 4 * s;
        dc.DrawText(tPos, new Point(x, timeY));
        dc.DrawText(tDur, new Point(x + w - tDur.Width, timeY));

        // Botones.
        double by = timeY + tPos.Height + 10 * s;
        double ico = 9 * s;
        double cx0 = x + ico;
        if (by + ico > b.Bottom) by = b.Bottom - ico - 2;
        bool playing = MediaControl.IsPlaying || (c.Media?.IsPlaying ?? false);
        DrawPrev(dc, new Point(cx0, by), ico, MediaControl.CanPrevious || hasSong);
        var playC = new Point(cx0 + 38 * s, by);
        dc.DrawEllipse(Paint.Brush(Colors.White, 0.14), Paint.Pen(Colors.White, 0.12, 1), playC, ico * 1.55, ico * 1.55);
        if (playing) DrawPause(dc, playC, ico * 0.8); else DrawPlay(dc, playC, ico * 0.8);
        var nextC = new Point(cx0 + 76 * s, by);
        DrawNext(dc, nextC, ico, MediaControl.CanNext || hasSong);

        double hit = 16 * s;
        _prevHit = HitRect(new Point(cx0, by), hit, b);
        _playHit = HitRect(playC, hit * 1.2, b);
        _nextHit = HitRect(nextC, hit, b);

        if (recentW > 0) DrawRecent(dc, c, new Rect(b.Right - pad - recentW, artRect.Y, recentW, art), s);
    }

    private void DrawRecent(DrawingContext dc, VisualContext c, Rect r, double s)
    {
        var head = Paint.Text("ANTES", 10 * s, Paint.Brush(c.Palette[0], 0.85), c.PixelsPerDip, FontWeights.Bold);
        dc.DrawText(head, new Point(r.X, r.Y));
        double y = r.Y + head.Height + 6 * s;
        double th = Math.Min(30 * s, (r.Bottom - y) / 3 - 6 * s);
        if (_recent.Count == 0)
        {
            var none = Paint.Text("Aquí aparecen las canciones anteriores", 11 * s, Paint.Brush(Colors.White, 0.45), c.PixelsPerDip, maxWidth: r.Width);
            dc.DrawText(none, new Point(r.X, y));
            return;
        }
        foreach (var item in _recent)
        {
            if (y + th > r.Bottom + 1) break;
            DrawCover(dc, c, item.Art, new Rect(r.X, y, th, th), 4 * s);
            var t = Paint.Text(item.Title, 12 * s, Paint.Brush(Colors.White, 0.9), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: r.Width - th - 8 * s);
            var a = Paint.Text(item.Artist, 10.5 * s, Paint.Brush(Colors.White, 0.55), c.PixelsPerDip, maxWidth: r.Width - th - 8 * s);
            dc.DrawText(t, new Point(r.X + th + 8 * s, y + (th - t.Height - a.Height) / 2));
            dc.DrawText(a, new Point(r.X + th + 8 * s, y + (th - t.Height - a.Height) / 2 + t.Height));
            y += th + 6 * s;
        }
    }

    public override bool OnClick(Point p, VisualContext c)
    {
        if (_playHit.Contains(p)) { MediaControl.TogglePlayPause(); return true; }
        if (_prevHit.Contains(p)) { MediaControl.Previous(); return true; }
        if (_nextHit.Contains(p)) { MediaControl.Next(); return true; }
        return false;
    }

    // ---- Dibujo ----

    private static Rect HitRect(Point center, double half, Rect b) =>
        new(center.X - half - b.X, center.Y - half - b.Y, half * 2, half * 2);

    internal static void DrawCover(DrawingContext dc, VisualContext c, BitmapSource? art, Rect r, double radius)
    {
        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.35), null, new Rect(r.X + 2, r.Y + 3, r.Width, r.Height), radius, radius);
        dc.PushClip(new RectangleGeometry(r, radius, radius));
        if (art != null)
        {
            dc.DrawImage(art, r);
        }
        else
        {
            var g = new LinearGradientBrush(c.Palette[2], c.Palette[0], 45);
            g.Freeze();
            dc.DrawRectangle(g, null, r);
            var note = Paint.Text("♪", r.Height * 0.5, Paint.Brush(Colors.White, 0.8), c.PixelsPerDip, FontWeights.Bold);
            dc.DrawText(note, new Point(r.X + (r.Width - note.Width) / 2, r.Y + (r.Height - note.Height) / 2));
        }
        dc.Pop();
        dc.DrawRoundedRectangle(null, Paint.Pen(Colors.White, 0.12, 1), r, radius, radius);
    }

    private static void Shadowed(DrawingContext dc, FormattedText t, Point p, double s)
    {
        var shadow = t.BuildGeometry(new Point(p.X + 1.2 * s, p.Y + 1.2 * s));
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, shadow);
        dc.DrawText(t, p);
    }

    private static void Triangle(DrawingContext dc, Brush b, Point a, Point p2, Point p3)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(a, true, true);
            ctx.LineTo(p2, true, true);
            ctx.LineTo(p3, true, true);
        }
        g.Freeze();
        dc.DrawGeometry(b, Paint.Pen(((SolidColorBrush)b).Color, 1, 1), g);
    }

    private static void DrawPlay(DrawingContext dc, Point c, double r) =>
        Triangle(dc, Paint.Brush(Colors.White), new Point(c.X - r * 0.55, c.Y - r), new Point(c.X - r * 0.55, c.Y + r), new Point(c.X + r, c.Y));

    private static void DrawPause(DrawingContext dc, Point c, double r)
    {
        var w = Paint.Brush(Colors.White);
        dc.DrawRoundedRectangle(w, null, new Rect(c.X - r * 0.8, c.Y - r, r * 0.55, r * 2), 1, 1);
        dc.DrawRoundedRectangle(w, null, new Rect(c.X + r * 0.25, c.Y - r, r * 0.55, r * 2), 1, 1);
    }

    private static void DrawPrev(DrawingContext dc, Point c, double r, bool enabled)
    {
        var b = Paint.Brush(Colors.White, enabled ? 0.9 : 0.35);
        dc.DrawRectangle(b, null, new Rect(c.X - r, c.Y - r * 0.8, r * 0.28, r * 1.6));
        Triangle(dc, (SolidColorBrush)b, new Point(c.X + r * 0.8, c.Y - r * 0.8), new Point(c.X + r * 0.8, c.Y + r * 0.8), new Point(c.X - r * 0.6, c.Y));
    }

    private static void DrawNext(DrawingContext dc, Point c, double r, bool enabled)
    {
        var b = Paint.Brush(Colors.White, enabled ? 0.9 : 0.35);
        dc.DrawRectangle(b, null, new Rect(c.X + r * 0.72, c.Y - r * 0.8, r * 0.28, r * 1.6));
        Triangle(dc, (SolidColorBrush)b, new Point(c.X - r * 0.8, c.Y - r * 0.8), new Point(c.X - r * 0.8, c.Y + r * 0.8), new Point(c.X + r * 0.6, c.Y));
    }
}
