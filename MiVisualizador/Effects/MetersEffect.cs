using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Dos vúmetros de aguja (izquierdo y derecho) estilo equipo de audio.</summary>
internal sealed class MetersEffect : Effect
{
    private static readonly double[] Marks = { -20, -10, -7, -5, -3, -2, -1, 0, 1, 2, 3 };
    private const double MinVu = -20, MaxVu = 3, SweepDeg = 48;

    private readonly Needle _left = new();
    private readonly Needle _right = new();
    private Brush? _face;
    private Brush? _bezel;

    private sealed class Needle
    {
        public double Pos, Vel, Led;

        public void Update(double rms, double dt)
        {
            double vu = 20 * Math.Log10(rms + 1e-6) + 12; // 0 VU = -12 dBFS (música actual suele ir fuerte)
            double target = Math.Clamp((vu - MinVu) / (MaxVu - MinVu), 0, 1.04);
            // Muelle amortiguado: la aguja sube rápido, rebota un poco y vuelve.
            double acc = (target - Pos) * 170 - Vel * 20;
            Vel += acc * dt;
            Pos = Math.Clamp(Pos + Vel * dt, -0.02, 1.06);
            Led = vu > 0 ? 1 : Math.Max(0, Led - dt * 3);
        }
    }

    private static readonly string[] ModeNames = { "Clásico", "Oscuro" };
    public override string[] Modes => ModeNames;
    private Brush? _darkFace;

    public override void Update(VisualContext c)
    {
        double dt = Math.Min(c.Dt, 0.03);
        int steps = (int)Math.Ceiling(c.Dt / dt);
        for (int i = 0; i < steps; i++)
        {
            _left.Update(c.Audio.LevelL, c.Dt / steps);
            _right.Update(c.Audio.LevelR, c.Dt / steps);
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double gap = 24;
        double mw = Math.Min((c.Width - gap * 3) / 2, c.Height * 0.86 * 1.6);
        double mh = mw / 1.6;
        double total = mw * 2 + gap;
        double x0 = (c.Width - total) / 2;
        double y0 = (c.Height - mh) / 2;
        if (mw < 60) return;

        DrawMeter(dc, c, new Rect(x0, y0, mw, mh), _left, "L");
        DrawMeter(dc, c, new Rect(x0 + mw + gap, y0, mw, mh), _right, "R");
    }

    private void DrawMeter(DrawingContext dc, VisualContext c, Rect r, Needle n, string label)
    {
        _bezel ??= Paint.Freeze(new LinearGradientBrush(Color.FromRgb(0x2C, 0x2B, 0x31), Color.FromRgb(0x12, 0x12, 0x16), 90));
        _face ??= Paint.Freeze(new LinearGradientBrush(Color.FromRgb(0xFF, 0xF3, 0xD9), Color.FromRgb(0xF0, 0xC2, 0x72), 90));

        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.4), null, new Rect(r.X + 4, r.Y + 6, r.Width, r.Height), 14, 14);
        dc.DrawRoundedRectangle(_bezel, Paint.Pen(Colors.White, 0.18, 1.2), r, 14, 14);

        var face = new Rect(r.X + r.Width * 0.05, r.Y + r.Height * 0.08, r.Width * 0.9, r.Height * 0.84);
        var faceGeo = new RectangleGeometry(face, 8, 8);
        dc.PushClip(faceGeo);
        _darkFace ??= Paint.Freeze(new LinearGradientBrush(Color.FromRgb(0x1C, 0x1A, 0x26), Color.FromRgb(0x0A, 0x09, 0x10), 90));
        dc.DrawRectangle(Mode == 1 ? _darkFace : _face, null, face);

        var pivot = new Point(face.X + face.Width / 2, face.Bottom + face.Height * 0.22);
        double radius = face.Height * 0.95;
        var ink = Mode == 1 ? Palette.Lerp(c.Palette[0], Colors.White, 0.6) : Color.FromRgb(0x2A, 0x22, 0x1A);
        var red = Mode == 1 ? c.Palette[3] : Color.FromRgb(0xC8, 0x2A, 0x22);

        // Zona roja (0 a +3).
        DrawArc(dc, pivot, radius * 0.9, Angle(0), Angle(MaxVu), Paint.Pen(red, 0.9, face.Height * 0.05));
        DrawArc(dc, pivot, radius * 0.86, Angle(MinVu), Angle(MaxVu), Paint.Pen(ink, 0.8, 1.2));

        double fs = Math.Max(8, face.Height * 0.09);
        foreach (double m in Marks)
        {
            double ang = Angle(m) * Math.PI / 180;
            var dir = new Vector(Math.Sin(ang), -Math.Cos(ang));
            bool major = m is -20 or -10 or -5 or 0 or 3;
            var p1 = pivot + dir * radius * 0.86;
            var p2 = pivot + dir * radius * (major ? 0.97 : 0.93);
            dc.DrawLine(Paint.Pen(m > 0 ? red : ink, 1, major ? 2 : 1.2), p1, p2);
            if (major)
            {
                var t = Paint.Text(m > 0 ? "+" + m : m.ToString(), fs, Paint.Brush(m >= 0 ? red : ink), c.PixelsPerDip, FontWeights.SemiBold);
                var tp = pivot + dir * radius * 1.07;
                dc.DrawText(t, new Point(tp.X - t.Width / 2, tp.Y - t.Height / 2));
            }
        }

        var vuText = Paint.Text("VU", fs * 1.6, Paint.Brush(ink, 0.85), c.PixelsPerDip, FontWeights.Bold, "Georgia");
        dc.DrawText(vuText, new Point(pivot.X - vuText.Width / 2, face.Y + face.Height * 0.52));
        var lt = Paint.Text(label, fs, Paint.Brush(ink, 0.6), c.PixelsPerDip, FontWeights.SemiBold);
        dc.DrawText(lt, new Point(face.X + 10, face.Y + 8));

        // Aguja.
        double na = (-SweepDeg + n.Pos * SweepDeg * 2) * Math.PI / 180;
        var ndir = new Vector(Math.Sin(na), -Math.Cos(na));
        dc.DrawLine(Paint.Pen(Colors.Black, 0.18, 3), pivot + new Vector(2, 2), pivot + ndir * radius * 0.98 + new Vector(2, 2));
        dc.DrawLine(Paint.Pen(Color.FromRgb(0x1A, 0x1A, 0x1A), 1, 1.8), pivot, pivot + ndir * radius * 0.98);

        // Luz cálida de retroiluminación.
        var glow = new RadialGradientBrush(Palette.WithAlpha(Colors.White, 0.35), Colors.Transparent);
        glow.Freeze();
        dc.DrawEllipse(glow, null, new Point(face.X + face.Width / 2, face.Y + face.Height * 0.3), face.Width * 0.45, face.Height * 0.45);
        dc.Pop();

        // Tapa del pivote y LED de pico.
        dc.DrawRoundedRectangle(_bezel, null, new Rect(face.X, face.Bottom - face.Height * 0.1, face.Width, face.Height * 0.1 + 2), 3, 3);
        var led = new Point(r.Right - r.Width * 0.09, r.Y + r.Height * 0.045 + 2);
        dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x40, 0x10, 0x10)), null, led, 4, 4);
        if (n.Led > 0)
        {
            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0xFF, 0x3B, 0x30), n.Led), null, led, 4, 4);
            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0xFF, 0x3B, 0x30), n.Led * 0.3), null, led, 10, 10);
        }
    }

    private static double Angle(double vu) => -SweepDeg + (vu - MinVu) / (MaxVu - MinVu) * SweepDeg * 2;

    private static void DrawArc(DrawingContext dc, Point pivot, double radius, double fromDeg, double toDeg, Pen pen)
    {
        Point P(double deg) => new(pivot.X + Math.Sin(deg * Math.PI / 180) * radius, pivot.Y - Math.Cos(deg * Math.PI / 180) * radius);
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(P(fromDeg), false, false);
            ctx.ArcTo(P(toDeg), new Size(radius, radius), 0, toDeg - fromDeg > 180, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
    }
}
