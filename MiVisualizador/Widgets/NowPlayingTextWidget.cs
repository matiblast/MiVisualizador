using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Solo el título y el artista, sin tarjeta: texto limpio sobre el fondo.</summary>
internal sealed class NowPlayingTextWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Izquierda", "Centrado", "Grande" };

    public override string Id => "nowtext";
    public override string Name => "Texto de la canción";
    public override string Group => "Texto e info";
    public override string Subtitle => "Título y artista";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(460, 90);

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (b.Width < 60 || b.Height < 20) return;
        bool has = c.Media != null;
        string title = has ? c.Media!.Title : "Nada sonando";
        string artist = has ? c.Media!.Artist : "";

        double scale = Mode == 2 ? 0.55 : 0.36;
        double fs = Math.Max(10, b.Height * scale);
        var t = Paint.Text(Mode == 2 ? title.ToUpperInvariant() : title, fs, Paint.Brush(Colors.White, has ? 1 : 0.5), c.PixelsPerDip,
            Mode == 2 ? FontWeights.Black : FontWeights.Bold, maxWidth: b.Width);
        var a = Paint.Text(artist, fs * (Mode == 2 ? 0.38 : 0.55), Paint.Brush(Mode == 2 ? c.Palette[0] : Colors.White, 0.75), c.PixelsPerDip,
            Mode == 2 ? FontWeights.SemiBold : FontWeights.Normal, maxWidth: b.Width);

        double total = t.Height + (artist.Length > 0 ? a.Height : 0);
        double y = b.Y + (b.Height - total) / 2;
        bool center = Mode >= 1;
        double tx = center ? b.X + (b.Width - t.Width) / 2 : b.X;
        double ax = center ? b.X + (b.Width - a.Width) / 2 : b.X;

        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, t.BuildGeometry(new Point(tx + 1.5, y + 1.5)));
        dc.DrawText(t, new Point(tx, y));
        if (artist.Length > 0)
        {
            dc.DrawGeometry(Paint.Brush(Colors.Black, 0.4), null, a.BuildGeometry(new Point(ax + 1, y + t.Height + 1)));
            dc.DrawText(a, new Point(ax, y + t.Height));
        }
    }
}
