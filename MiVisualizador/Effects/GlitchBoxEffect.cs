using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Recuadro con la canción que se rompe en los picos: cortes, desplazamiento RGB y ruido.</summary>
internal sealed class GlitchBoxEffect : Effect
{
    private readonly List<(double Y0, double Y1, double Dx)> _slices = new();
    private readonly List<Rect> _noise = new();
    private double _glitch;
    private double _reshuffle;
    private double _lastTreble;

    public override bool ShowsMediaInfo => true;
    private static readonly string[] ModeNames = { "Recuadro", "Solo título" };
    public override string[] Modes => ModeNames;

    private Rect Box(VisualContext c)
    {
        double w = Math.Min(c.Width * 0.82, c.Height * 3.2);
        double h = Math.Min(c.Height * 0.72, w / 2.8);
        return new Rect((c.Width - w) / 2, (c.Height - h) / 2, w, h);
    }

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        double trebleJump = a.Treble - _lastTreble;
        _lastTreble = a.Treble;
        if (a.Beat) _glitch = Math.Max(_glitch, 0.6 + a.Bass * 0.4);
        if (trebleJump > 0.08) _glitch = Math.Max(_glitch, 0.5);
        _glitch *= Math.Exp(-c.Dt * 6);

        _reshuffle -= c.Dt;
        if (_glitch > 0.08 && _reshuffle <= 0)
        {
            _reshuffle = 0.05;
            var box = Box(c);
            _slices.Clear();
            double y = box.Y - 4;
            while (y < box.Bottom + 4)
            {
                double hgt = c.Rand(4, box.Height * 0.22);
                double dx = c.Rng.NextDouble() < 0.55 ? c.Rand(-1, 1) * 40 * _glitch : 0;
                _slices.Add((y, y + hgt, dx));
                y += hgt;
            }
            _noise.Clear();
            int n = (int)(28 * _glitch);
            for (int i = 0; i < n; i++)
                _noise.Add(new Rect(c.Rand(box.X, box.Right), c.Rand(box.Y, box.Bottom), c.Rand(6, 60), c.Rand(1, 4)));
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var box = Box(c);
        if (_glitch < 0.06)
        {
            DrawContent(dc, c, box, null);
            return;
        }

        double off = 3 + _glitch * 9;
        dc.PushTransform(new TranslateTransform(-off, 0));
        DrawContent(dc, c, box, Color.FromRgb(0xFF, 0x2D, 0x55));
        dc.Pop();
        dc.PushTransform(new TranslateTransform(off, 0));
        DrawContent(dc, c, box, Color.FromRgb(0x2D, 0xF0, 0xFF));
        dc.Pop();

        foreach (var (y0, y1, dx) in _slices)
        {
            dc.PushClip(new RectangleGeometry(new Rect(box.X - 80, y0, box.Width + 160, y1 - y0)));
            dc.PushTransform(new TranslateTransform(dx, 0));
            DrawContent(dc, c, box, null);
            dc.Pop();
            dc.Pop();
        }

        foreach (var r in _noise)
            dc.DrawRectangle(Paint.Brush(c.Rng.NextDouble() < 0.5 ? Colors.White : c.Palette.Sample(c.Rng.NextDouble()), 0.55), null, r);

        for (double y = box.Y; y < box.Bottom; y += 4)
            dc.DrawRectangle(Paint.Brush(Colors.Black, 0.12 * _glitch), null, new Rect(box.X, y, box.Width, 1.5));
    }

    /// <summary>Dibuja el recuadro; con <paramref name="tint"/> solo dibuja contornos y texto en ese color.</summary>
    private void DrawContent(DrawingContext dc, VisualContext c, Rect box, Color? tint)
    {
        if (Mode == 1)
        {
            DrawBigTitle(dc, c, box, tint);
            return;
        }
        double pad = box.Height * 0.12;
        double art = box.Height - pad * 2;
        var artRect = new Rect(box.X + pad, box.Y + pad, art, art);
        double textX = artRect.Right + pad;
        double textW = box.Right - textX - pad;
        double titleSize = Math.Max(12, box.Height * 0.16);

        if (tint is Color t)
        {
            dc.DrawRectangle(null, Paint.Pen(t, 0.7, 2), box);
            dc.DrawRectangle(Paint.Brush(t, 0.25), null, artRect);
            DrawTexts(dc, c, textX, box, textW, titleSize, Paint.Brush(t, 0.75), Paint.Brush(t, 0.55));
            return;
        }

        dc.DrawRectangle(Paint.Brush(Color.FromRgb(0x0C, 0x0B, 0x14), 0.78), Paint.Pen(c.Palette[0], 0.9, 2), box);
        if (c.Art != null) dc.DrawImage(c.Art, artRect);
        else dc.DrawRectangle(Paint.Brush(c.Palette[2], 0.6), null, artRect);
        dc.DrawRectangle(null, Paint.Pen(Colors.White, 0.25, 1), artRect);
        DrawTexts(dc, c, textX, box, textW, titleSize, Paint.Brush(Colors.White), Paint.Brush(c.Palette[0], 0.9));

        // Barras pequeñas en la parte baja del recuadro.
        int n = 40;
        double slot = textW / n;
        double baseY = box.Bottom - pad;
        for (int i = 0; i < n && slot > 1; i++)
        {
            double v = c.Audio.Bars[i * AudioFrame.BarCount / n];
            double bh = 2 + v * box.Height * 0.25;
            dc.DrawRectangle(Paint.Brush(c.Palette.Sample((double)i / n), 0.9), null,
                new Rect(textX + i * slot, baseY - bh, slot * 0.6, bh));
        }
    }

    private static void DrawTexts(DrawingContext dc, VisualContext c, double x, Rect box, double w, double size, Brush title, Brush artist)
    {
        if (w < 40) return;
        var tag = Paint.Text("▶ NOW PLAYING", size * 0.45, artist, c.PixelsPerDip, FontWeights.Bold, "Consolas", w);
        var t = Paint.Text(c.Title.ToUpperInvariant(), size, title, c.PixelsPerDip, FontWeights.Bold, "Consolas", w);
        var ar = Paint.Text(c.Artist, size * 0.6, artist, c.PixelsPerDip, FontWeights.Normal, "Consolas", w);
        double y = box.Y + box.Height * 0.12;
        dc.DrawText(tag, new Point(x, y));
        dc.DrawText(t, new Point(x, y + tag.Height + 4));
        dc.DrawText(ar, new Point(x, y + tag.Height + t.Height + 6));
    }

    private static void DrawBigTitle(DrawingContext dc, VisualContext c, Rect box, Color? tint)
    {
        double size = Math.Max(14, box.Height * 0.36);
        var titleBrush = tint is Color t ? Paint.Brush(t, 0.8) : Paint.Brush(Colors.White);
        var artistBrush = tint is Color t2 ? Paint.Brush(t2, 0.6) : Paint.Brush(c.Palette[0], 0.95);
        var title = Paint.Text(c.Title.ToUpperInvariant(), size, titleBrush, c.PixelsPerDip, FontWeights.Black, "Consolas", c.Width * 0.92);
        var artist = Paint.Text(c.Artist.ToUpperInvariant(), size * 0.38, artistBrush, c.PixelsPerDip, FontWeights.Bold, "Consolas", c.Width * 0.92);
        double blockH = title.Height + (c.Artist.Length > 0 ? artist.Height + 6 : 0);
        double y = box.Y + (box.Height - blockH) / 2;
        dc.DrawText(title, new Point((c.Width - title.Width) / 2, y));
        if (c.Artist.Length > 0) dc.DrawText(artist, new Point((c.Width - artist.Width) / 2, y + title.Height + 6));
        if (tint == null)
        {
            double lineY = y + blockH + 10;
            double lw = Math.Max(title.Width, 120) * (0.3 + c.Audio.Volume * 0.7);
            dc.DrawRectangle(Paint.Brush(c.Palette[3], 0.9), null, new Rect((c.Width - lw) / 2, lineY, lw, 3));
        }
    }
}
