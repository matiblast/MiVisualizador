using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>Espacio de cada disco: tarjetas con icono y barra, anillos con brillo, o una línea mínima.</summary>
internal sealed class DiskSpaceWidget : DesktopWidget
{
    private static readonly string[] ModeNames = { "Tarjetas", "Anillos", "Mínimo" };
    private static readonly Color Danger = Color.FromRgb(0xFF, 0x5C, 0x6C);

    private sealed record Disk(string Letter, string Label, long Free, long Total)
    {
        public double Used => Total <= 0 ? 0 : 1 - (double)Free / Total;
    }

    private List<Disk> _disks = new();
    private DateTime _lastRead;
    private double _appear; // 0→1 animación al aparecer

    public override string Id => "disk";
    public override string Name => "Espacio en disco";
    public override string Group => "Texto e info";
    public override string Subtitle => "Libre en cada disco";
    public override string[] Modes => ModeNames;
    public override Size DefaultSize => new(380, 120);

    public override void Update(VisualContext c)
    {
        _appear = Math.Min(1, _appear + c.Dt * 1.6);
        if ((DateTime.Now - _lastRead).TotalSeconds < 15 && _disks.Count > 0) return;
        _lastRead = DateTime.Now;
        try
        {
            _disks = DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new Disk(d.Name.TrimEnd('\\'), SafeLabel(d), d.AvailableFreeSpace, d.TotalSize))
                .ToList();
        }
        catch
        {
            // Si un disco no responde, se queda la lectura anterior.
        }
    }

    private static string SafeLabel(DriveInfo d)
    {
        try { return string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Disco local" : d.VolumeLabel; }
        catch { return "Disco local"; }
    }

    private static string Size(long bytes)
    {
        double gb = bytes / 1073741824.0;
        return gb >= 1000 ? $"{gb / 1024:0.0} TB" : gb >= 100 ? $"{gb:0} GB" : $"{gb:0.0} GB";
    }

    private static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        if (_disks.Count == 0 || b.Width < 80 || b.Height < 24) return;
        switch (Mode)
        {
            case 1: Rings(dc, c, b); break;
            case 2: Minimal(dc, c, b); break;
            default: Cards(dc, c, b); break;
        }
    }

    // ---- Tarjetas: icono de disco, nombre, libres/total, porcentaje grande y barra gruesa ----

    private void Cards(DrawingContext dc, VisualContext c, Rect b)
    {
        double gap = 10;
        double cardH = Math.Min(110, (b.Height - gap * (_disks.Count - 1)) / _disks.Count);
        double k = Math.Clamp(cardH / 100, 0.45, 2);
        double grow = Ease(_appear);

        for (int i = 0; i < _disks.Count; i++)
        {
            var d = _disks[i];
            var card = new Rect(b.X, b.Y + i * (cardH + gap), b.Width, cardH);
            var bg = new LinearGradientBrush(Color.FromArgb(0xC8, 0x18, 0x16, 0x26), Color.FromArgb(0xA0, 0x10, 0x0F, 0x1A), 90);
            bg.Freeze();
            dc.DrawRoundedRectangle(bg, Paint.Pen(Colors.White, 0.10, 1), card, 14 * k, 14 * k);

            double pad = 14 * k;
            double icon = cardH - pad * 2 - 18 * k;
            icon = Math.Min(icon, 44 * k);
            var iconRect = new Rect(card.X + pad, card.Y + pad, icon, icon);
            DrawDriveIcon(dc, c, iconRect, d.Used > 0.9);

            double tx = iconRect.Right + 12 * k;
            var pct = Paint.Text($"{d.Used * 100:0}%", 26 * k, Paint.Brush(d.Used > 0.9 ? Danger : Colors.White), c.PixelsPerDip, FontWeights.Bold);
            double textW = card.Right - pad - pct.Width - 10 * k - tx;
            var name = Paint.Text($"{d.Label} ({d.Letter})", 15 * k, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: Math.Max(20, textW));
            var free = Paint.Text($"{Size(d.Free)} libres de {Size(d.Total)}", 12 * k, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip, maxWidth: Math.Max(20, textW));
            dc.DrawText(name, new Point(tx, iconRect.Y + 1 * k));
            dc.DrawText(free, new Point(tx, iconRect.Y + name.Height + 1 * k));
            dc.DrawText(pct, new Point(card.Right - pad - pct.Width, iconRect.Y + (icon - pct.Height) / 2));

            // Barra: pista, relleno con degradado de la paleta, brillo y marcas cada 25 %.
            double barH = Math.Max(5, 9 * k);
            var track = new Rect(card.X + pad, card.Bottom - pad - barH, card.Width - pad * 2, barH);
            dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.10), null, track, barH / 2, barH / 2);
            double fw = Math.Max(barH, track.Width * d.Used * grow);
            var fillRect = new Rect(track.X, track.Y, fw, barH);
            Brush fill;
            if (d.Used > 0.9)
            {
                fill = Paint.Brush(Danger);
            }
            else
            {
                var g = new LinearGradientBrush(c.Palette[0], c.Palette[2], 0);
                g.Freeze();
                fill = g;
            }
            dc.DrawRoundedRectangle(fill, null, new Rect(fillRect.X, fillRect.Y - 2, fillRect.Width, fillRect.Height + 4), barH, barH);
            dc.PushOpacity(0.35);
            dc.DrawRoundedRectangle(fill, null, new Rect(fillRect.X - 2, fillRect.Y - 4, fillRect.Width + 4, fillRect.Height + 8), barH, barH);
            dc.Pop();
            dc.DrawRoundedRectangle(fill, null, fillRect, barH / 2, barH / 2);
            dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.25), null, new Rect(fillRect.X + 2, fillRect.Y + 1, Math.Max(0, fillRect.Width - 4), barH * 0.35), barH / 4, barH / 4);
            for (int m = 1; m < 4; m++)
            {
                double mx = track.X + track.Width * m / 4;
                dc.DrawRectangle(Paint.Brush(Colors.Black, 0.35), null, new Rect(mx - 0.75, track.Y + 1, 1.5, barH - 2));
            }
        }
    }

    /// <summary>Icono de disco duro dibujado a mano: caja redondeada con ranura y luz.</summary>
    private static void DrawDriveIcon(DrawingContext dc, VisualContext c, Rect r, bool danger)
    {
        var body = new LinearGradientBrush(Color.FromRgb(0x3A, 0x38, 0x4C), Color.FromRgb(0x22, 0x20, 0x30), 90);
        body.Freeze();
        dc.DrawRoundedRectangle(body, Paint.Pen(Colors.White, 0.18, 1), r, r.Width * 0.2, r.Width * 0.2);
        double s = r.Width;
        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.45), null,
            new Rect(r.X + s * 0.18, r.Y + s * 0.58, s * 0.64, s * 0.12), s * 0.05, s * 0.05);
        Color led = danger ? Danger : c.Palette[0];
        dc.DrawEllipse(Paint.Brush(led, 0.35), null, new Point(r.X + s * 0.75, r.Y + s * 0.3), s * 0.14, s * 0.14);
        dc.DrawEllipse(Paint.Brush(led), null, new Point(r.X + s * 0.75, r.Y + s * 0.3), s * 0.07, s * 0.07);
        dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.12), null, new Rect(r.X + s * 0.15, r.Y + s * 0.2, s * 0.4, s * 0.08), s * 0.04, s * 0.04);
    }

    // ---- Anillos: arco con degradado y brillo, libres en el centro ----

    private void Rings(DrawingContext dc, VisualContext c, Rect b)
    {
        int n = _disks.Count;
        double slot = b.Width / n;
        double labelH = Math.Min(40, b.Height * 0.28);
        double r = Math.Min(slot * 0.38, (b.Height - labelH) * 0.42);
        double thick = Math.Max(5, r * 0.17);
        double grow = Ease(_appear);

        for (int i = 0; i < n; i++)
        {
            var d = _disks[i];
            var ctr = new Point(b.X + slot * i + slot / 2, b.Y + r + thick);
            Color a = d.Used > 0.9 ? Danger : c.Palette[0];
            Color z = d.Used > 0.9 ? Danger : c.Palette[2];

            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x14, 0x12, 0x1E), 0.75), null, ctr, r + thick * 0.9, r + thick * 0.9);
            dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.10, thick), ctr, r, r);

            var grad = new LinearGradientBrush(a, z, 45);
            grad.Freeze();
            double frac = d.Used * grow;
            Arc(dc, ctr, r, frac, new Pen(grad, thick * 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, 0.18);
            Arc(dc, ctr, r, frac, new Pen(grad, thick) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, 1);

            var freeT = Paint.Text(Size(d.Free), r * 0.36, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold);
            var freeL = Paint.Text("libres", r * 0.2, Paint.Brush(Colors.White, 0.6), c.PixelsPerDip);
            double th = freeT.Height + freeL.Height;
            dc.DrawText(freeT, new Point(ctr.X - freeT.Width / 2, ctr.Y - th / 2));
            dc.DrawText(freeL, new Point(ctr.X - freeL.Width / 2, ctr.Y - th / 2 + freeT.Height));

            double fs = Math.Clamp(r * 0.26, 9, 16);
            var name = Paint.Text($"{d.Label} ({d.Letter})", fs, Paint.Brush(Colors.White, 0.92), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: slot - 8);
            var pct = Paint.Text($"{d.Used * 100:0}% usado de {Size(d.Total)}", fs * 0.85, Paint.Brush(Colors.White, 0.55), c.PixelsPerDip, maxWidth: slot - 8);
            double ty = ctr.Y + r + thick * 1.4 + 4;
            dc.DrawText(name, new Point(ctr.X - name.Width / 2, ty));
            dc.DrawText(pct, new Point(ctr.X - pct.Width / 2, ty + name.Height));
        }
    }

    private static void Arc(DrawingContext dc, Point ctr, double r, double fraction, Pen pen, double opacity)
    {
        fraction = Math.Clamp(fraction, 0, 0.9999);
        if (fraction <= 0.002) return;
        pen.Freeze();
        double a = fraction * Math.PI * 2;
        var start = new Point(ctr.X, ctr.Y - r);
        var end = new Point(ctr.X + Math.Sin(a) * r, ctr.Y - Math.Cos(a) * r);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new System.Windows.Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        if (opacity < 1) dc.PushOpacity(opacity);
        dc.DrawGeometry(null, pen, g);
        if (opacity < 1) dc.Pop();
    }

    // ---- Mínimo: una línea por disco, discreta, para una esquina ----

    private void Minimal(DrawingContext dc, VisualContext c, Rect b)
    {
        double rowH = Math.Min(34, b.Height / _disks.Count);
        double fs = Math.Clamp(rowH * 0.42, 9, 16);
        double grow = Ease(_appear);
        for (int i = 0; i < _disks.Count; i++)
        {
            var d = _disks[i];
            double y = b.Y + i * rowH;
            var t = Paint.Text($"{d.Letter}  {Size(d.Free)} libres", fs, Paint.Brush(Colors.White, 0.9), c.PixelsPerDip, FontWeights.SemiBold);
            dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, t.BuildGeometry(new Point(b.X + 1, y + 1)));
            dc.DrawText(t, new Point(b.X, y));
            double bx = b.X + t.Width + 12, bw = Math.Max(20, b.Right - bx);
            double bh = 3;
            double by = y + t.Height / 2 - bh / 2;
            dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.15), null, new Rect(bx, by, bw, bh), 1.5, 1.5);
            dc.DrawRoundedRectangle(Paint.Brush(d.Used > 0.9 ? Danger : c.Palette[0]), null, new Rect(bx, by, Math.Max(bh, bw * d.Used * grow), bh), 1.5, 1.5);
        }
    }
}
