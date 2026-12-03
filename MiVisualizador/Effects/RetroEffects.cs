using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Casete con ruedas que giran según el volumen y la canción escrita en la etiqueta.</summary>
internal sealed class CassetteEffect : Effect
{
    private double _angle;
    private Brush? _shell;
    private static readonly string[] CassetteModes = { "Oscuro", "Transparente" };
    public override string[] Modes => CassetteModes;

    public override bool ShowsMediaInfo => true;

    public override void Update(VisualContext c) =>
        _angle = (_angle + c.Dt * (50 + c.Audio.Volume * 380)) % 360;

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double w = Math.Min(c.Width * 0.62, c.Height * 0.9 * 1.56);
        double h = w / 1.56;
        var r = new Rect((c.Width - w) / 2, (c.Height - h) / 2, w, h);
        double s = w / 400; // unidad relativa

        _shell ??= Paint.Freeze(new LinearGradientBrush(Color.FromRgb(0x2E, 0x2C, 0x38), Color.FromRgb(0x15, 0x14, 0x1B), 90));
        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.4), null, new Rect(r.X + 5 * s, r.Y + 8 * s, w, h), 14 * s, 14 * s);
        Brush shell = _shell!;
        if (Mode == 1)
        {
            var clear = new LinearGradientBrush(Palette.WithAlpha(c.Palette[1], 0.35), Palette.WithAlpha(c.Palette[2], 0.55), 90);
            clear.Freeze();
            shell = clear;
        }
        dc.DrawRoundedRectangle(shell, Paint.Pen(Colors.White, Mode == 1 ? 0.5 : 0.22, 2), r, 14 * s, 14 * s);

        // Etiqueta con los colores de la paleta.
        var label = new Rect(r.X + w * 0.06, r.Y + h * 0.07, w * 0.88, h * 0.58);
        var labelBrush = new LinearGradientBrush(c.Palette.ToGradient(0.92), 0);
        labelBrush.Freeze();
        dc.DrawRoundedRectangle(labelBrush, null, label, 6 * s, 6 * s);
        dc.DrawRectangle(Paint.Brush(Color.FromRgb(0xFA, 0xF4, 0xE6), 0.95), null,
            new Rect(label.X, label.Y + h * 0.05, label.Width, h * 0.17));
        var ink = Color.FromRgb(0x22, 0x1E, 0x2A);
        var title = Paint.Text(c.Title, h * 0.075, Paint.Brush(ink), c.PixelsPerDip, FontWeights.Bold, "Segoe Print", label.Width - 24 * s);
        dc.DrawText(title, new Point(label.X + 12 * s, label.Y + h * 0.05 + (h * 0.17 - title.Height) / 2));
        var side = Paint.Text("A", h * 0.09, Paint.Brush(Colors.White, 0.9), c.PixelsPerDip, FontWeights.Black);
        dc.DrawText(side, new Point(label.X + 10 * s, label.Bottom - side.Height - 4 * s));
        var artist = Paint.Text(c.Artist, h * 0.05, Paint.Brush(Colors.White, 0.9), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: label.Width * 0.6);
        dc.DrawText(artist, new Point(label.Right - artist.Width - 12 * s, label.Bottom - artist.Height - 6 * s));

        // Ventana con las ruedas.
        var win = new Rect(r.X + w * 0.24, r.Y + h * 0.31, w * 0.52, h * 0.25);
        dc.DrawRoundedRectangle(Paint.Brush(Color.FromRgb(0x0E, 0x0C, 0x12), 0.95), Paint.Pen(Colors.White, 0.25, 1.5), win, win.Height / 2, win.Height / 2);
        double reelR = win.Height * 0.42;
        var leftC = new Point(win.X + win.Width * 0.22, win.Y + win.Height / 2);
        var rightC = new Point(win.Right - win.Width * 0.22, win.Y + win.Height / 2);
        var tape = Paint.Brush(Color.FromRgb(0x3B, 0x2A, 0x22));
        dc.DrawEllipse(tape, null, leftC, reelR * 1.05, reelR * 1.05);
        dc.DrawEllipse(tape, null, rightC, reelR * 0.72, reelR * 0.72);
        dc.DrawLine(Paint.Pen(Color.FromRgb(0x3B, 0x2A, 0x22), 1, 2), new Point(leftC.X, leftC.Y + reelR * 1.05), new Point(rightC.X, rightC.Y + reelR * 0.72));
        DrawHub(dc, leftC, reelR * 0.42);
        DrawHub(dc, rightC, reelR * 0.42);

        // Pieza inferior y tornillos.
        var bottom = new StreamGeometry();
        using (var g = bottom.Open())
        {
            g.BeginFigure(new Point(r.X + w * 0.2, r.Bottom), true, true);
            g.LineTo(new Point(r.X + w * 0.25, r.Y + h * 0.78), true, true);
            g.LineTo(new Point(r.Right - w * 0.25, r.Y + h * 0.78), true, true);
            g.LineTo(new Point(r.Right - w * 0.2, r.Bottom), true, true);
        }
        bottom.Freeze();
        dc.DrawGeometry(Paint.Brush(Color.FromRgb(0x3A, 0x38, 0x46)), Paint.Pen(Colors.White, 0.15, 1), bottom);
        foreach (double fx in new[] { 0.36, 0.64 })
            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x0A, 0x0A, 0x0E)), null, new Point(r.X + w * fx, r.Y + h * 0.9), 5 * s, 5 * s);
        foreach (var p in new[] { new Point(r.X + 14 * s, r.Y + 14 * s), new Point(r.Right - 14 * s, r.Y + 14 * s),
                                  new Point(r.X + 14 * s, r.Bottom - 14 * s), new Point(r.Right - 14 * s, r.Bottom - 14 * s) })
        {
            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x9A, 0x9C, 0xA6)), null, p, 4 * s, 4 * s);
            dc.DrawLine(Paint.Pen(Colors.Black, 0.6, 1), new Point(p.X - 3 * s, p.Y), new Point(p.X + 3 * s, p.Y));
        }
    }

    private void DrawHub(DrawingContext dc, Point center, double r)
    {
        dc.PushTransform(new RotateTransform(_angle, center.X, center.Y));
        dc.DrawEllipse(Paint.Brush(Color.FromRgb(0xF2, 0xF0, 0xEA)), null, center, r, r);
        for (int k = 0; k < 6; k++)
        {
            dc.PushTransform(new RotateTransform(k * 60, center.X, center.Y));
            dc.DrawRectangle(Paint.Brush(Color.FromRgb(0x1A, 0x18, 0x20)), null, new Rect(center.X - r * 0.12, center.Y - r * 0.95, r * 0.24, r * 0.35));
            dc.Pop();
        }
        dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x1A, 0x18, 0x20)), null, center, r * 0.35, r * 0.35);
        dc.Pop();
    }
}

/// <summary>
/// CD: portada impresa en el disco, arcoíris iridiscente que se mueve con la luz, anillo central de plástico
/// transparente y agujero de verdad. Modos: rueda en la esquina con el título en curva, disco saliendo de su
/// caja con el título al lado, o la cara plateada sola.
/// </summary>
internal sealed class CdEffect : Effect
{
    private const int Wedges = 120;
    private static readonly string[] CdModes = { "Rueda de canción", "Con título", "Solo disco" };

    private double _angle;
    private double _sheen;
    private double _slide;        // 0 dentro de la caja … 1 fuera
    private Brush? _silver;
    private readonly Color[] _hues = new Color[Wedges];

    public override string[] Modes => CdModes;
    public override bool ShowsMediaInfo => Mode != 2;

    public CdEffect()
    {
        for (int i = 0; i < Wedges; i++)
        {
            // Dos vueltas al arcoíris por giro, como el reflejo real de un CD.
            double hue = (i * 2.0 / Wedges * 360) % 360;
            _hues[i] = Palette.FromHsv(hue, 0.85, 1);
        }
    }

    public override void Update(VisualContext c)
    {
        bool playing = c.Media?.IsPlaying ?? c.Audio.HasSignal;
        _angle = (_angle + c.Dt * (playing ? 120 + c.Audio.Volume * 120 : 0)) % 360;
        _sheen = (_sheen + c.Dt * (8 + c.Audio.Treble * 40)) % 360;
        _slide += ((playing ? 1 : 0.35) - _slide) * (1 - Math.Exp(-c.Dt * 3));
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        _silver ??= Paint.Freeze(new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(0xF6, 0xF7, 0xFA), 0.2),
                new(Color.FromRgb(0xC2, 0xC8, 0xD2), 0.7),
                new(Color.FromRgb(0xE6, 0xE9, 0xEE), 0.95),
                new(Color.FromRgb(0x9A, 0xA0, 0xAA), 1),
            }));

        switch (Mode)
        {
            case 0: RenderWheel(dc, c); break;
            case 1: RenderCase(dc, c); break;
            default:
                double r = Math.Min(c.Width, c.Height) / 2 - 6;
                DrawDisc(dc, c, new Point(c.Width / 2, c.Height / 2), r, printed: false);
                break;
        }
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>Dibuja el disco completo.</summary>
    private void DrawDisc(DrawingContext dc, VisualContext c, Point center, double R, bool printed, bool curvedTitle = false, bool grayHub = false)
    {
        if (R < 12) return;
        double hole = R * 0.15, hub = R * 0.33;
        var ring = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(center, R, R), new EllipseGeometry(center, hole, hole));
        ring.Freeze();

        dc.DrawEllipse(Paint.Brush(Colors.Black, 0.4), null, new Point(center.X + 5, center.Y + 8), R, R);
        dc.PushClip(ring);

        // Base plateada.
        dc.DrawRectangle(_silver, null, new Rect(center.X - R, center.Y - R, R * 2, R * 2));

        // Cara impresa con la portada (gira con el disco).
        if (printed)
        {
            dc.PushTransform(new RotateTransform(_angle, center.X, center.Y));
            dc.PushClip(new EllipseGeometry(center, R * 0.975, R * 0.975));
            if (c.Art != null) dc.DrawImage(c.Art, new Rect(center.X - R, center.Y - R, R * 2, R * 2));
            else
            {
                var g = new LinearGradientBrush(c.Palette[1], c.Palette[3], 45);
                g.Freeze();
                dc.DrawRectangle(g, null, new Rect(center.X - R, center.Y - R, R * 2, R * 2));
            }
            dc.Pop();
            dc.Pop();
            // El título queda fijo a la derecha (legible) aunque el disco gire.
            if (curvedTitle)
            {
                dc.PushClip(new EllipseGeometry(center, R * 0.975, R * 0.975));
                DrawCurvedTitle(dc, c, center, R);
                dc.Pop();
            }
        }

        // Arcoíris iridiscente: cuñas de color que siguen a la luz (no giran con el disco).
        double irid = printed ? 0.035 + c.Audio.Treble * 0.04 : 0.26 + c.Audio.Treble * 0.12;
        dc.PushOpacity(Math.Min(0.6, irid));
        dc.PushTransform(new RotateTransform(_sheen, center.X, center.Y));
        double step = Math.PI * 2 / Wedges;
        for (int i = 0; i < Wedges; i++)
        {
            double a0 = i * step, a1 = a0 + step * 1.6;
            var wedge = new StreamGeometry();
            using (var ctx = wedge.Open())
            {
                ctx.BeginFigure(center, true, true);
                ctx.LineTo(new Point(center.X + Math.Cos(a0) * R, center.Y + Math.Sin(a0) * R), false, false);
                ctx.LineTo(new Point(center.X + Math.Cos(a1) * R, center.Y + Math.Sin(a1) * R), false, false);
            }
            wedge.Freeze();
            dc.DrawGeometry(Paint.Brush(_hues[i]), null, wedge);
        }
        dc.Pop();
        dc.Pop();

        // Brillo blanco de la lámpara, en diagonal y fijo.
        var shine = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Colors.Transparent, 0.32),
                new(Palette.WithAlpha(Colors.White, printed ? 0.22 : 0.4), 0.46),
                new(Colors.Transparent, 0.56),
                new(Palette.WithAlpha(Colors.White, printed ? 0.08 : 0.18), 0.78),
                new(Colors.Transparent, 0.86),
            }, new Point(0, 0), new Point(1, 1));
        shine.Freeze();
        dc.DrawRectangle(shine, null, new Rect(center.X - R, center.Y - R, R * 2, R * 2));
        dc.Pop();

        if (grayHub)
        {
            // Centro como en Weyv: anillo gris claro, disco gris oscuro y agujero negro.
            var ringBrush = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0xB8, 0xBA, 0xC0), 0.6),
                    new(Color.FromRgb(0xE4, 0xE5, 0xE9), 0.85),
                    new(Color.FromRgb(0xA0, 0xA2, 0xA8), 1),
                });
            ringBrush.Freeze();
            dc.DrawEllipse(ringBrush, Paint.Pen(Colors.White, 0.6, 1.2), center, R * 0.33, R * 0.33);
            var inner = new RadialGradientBrush(Color.FromRgb(0x4A, 0x4B, 0x50), Color.FromRgb(0x32, 0x33, 0x38));
            inner.Freeze();
            dc.DrawEllipse(inner, Paint.Pen(Colors.Black, 0.4, 1), center, R * 0.265, R * 0.265);
            dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x06, 0x06, 0x08)), null, center, R * 0.105, R * 0.105);
            dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.6, Math.Max(1.2, R * 0.01)), center, R - 0.5, R - 0.5);
            return;
        }

        // Anillo central de plástico transparente con un aro espejado.
        var hubRing = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(center, hub, hub), new EllipseGeometry(center, hole, hole));
        hubRing.Freeze();
        var clear = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(Colors.White, 0.35), 0.45),
                new(Palette.WithAlpha(Color.FromRgb(0xD8, 0xDE, 0xE8), 0.6), 0.75),
                new(Palette.WithAlpha(Colors.White, 0.25), 1),
            });
        clear.Freeze();
        dc.DrawGeometry(clear, null, hubRing);
        dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.9, Math.Max(1.5, R * 0.012)), center, hub, hub);
        dc.DrawEllipse(null, Paint.Pen(Color.FromRgb(0x9A, 0xA0, 0xAA), 0.9, Math.Max(1, R * 0.02)), center, hub * 0.72, hub * 0.72);
        dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.6, 1.2), center, hole, hole);
        // Borde exterior con filo de luz.
        dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.7, Math.Max(1.2, R * 0.01)), center, R - 0.5, R - 0.5);
    }

    private static void DrawCurvedTitle(DrawingContext dc, VisualContext c, Point center, double R)
    {
        string text = c.Title.ToUpperInvariant();
        double size = Math.Max(10, R * 0.125);
        double radius = R * 0.63;
        double ang = -52 * Math.PI / 180, end = 70 * Math.PI / 180;
        var brush = Paint.Brush(Colors.White, 0.95);
        var shadow = Paint.Brush(Colors.Black, 0.45);
        var face = new Typeface(new FontFamily("Bahnschrift SemiBold Condensed, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Condensed);
        for (int i = 0; i < text.Length; i++)
        {
            string ch = ang + 0.12 > end && i < text.Length - 1 ? "…" : text[i].ToString();
            var ft = new FormattedText(ch, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, c.PixelsPerDip);
            var sh = new FormattedText(ch, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, shadow, c.PixelsPerDip);
            var p = new Point(center.X + Math.Cos(ang) * radius, center.Y + Math.Sin(ang) * radius);
            dc.PushTransform(new RotateTransform(ang * 180 / Math.PI + 90, p.X, p.Y));
            dc.DrawText(sh, new Point(p.X + 1, p.Y - ft.Height / 2 + 1));
            dc.DrawText(ft, new Point(p.X, p.Y - ft.Height / 2));
            dc.Pop();
            ang += (ft.WidthIncludingTrailingWhitespace + size * 0.06) / radius;
            if (ch == "…") break;
        }
    }

    // ---- Rueda en la esquina: el disco ocupa todo el widget con el título en curva ----

    private readonly System.Collections.Generic.List<(string Title, string Artist, System.Windows.Media.Imaging.BitmapSource? Art)> _history = new();
    private string _historyKey = "";
    private object? _tintArt;
    private Color _tint = Colors.White;

    private void TrackHistory(VisualContext c)
    {
        if (c.Media == null) return;
        string key = c.Media.Title + "\u0001" + c.Media.Artist;
        if (key == _historyKey)
        {
            if (_history.Count > 0 && _history[0].Art == null && c.Art != null) _history[0] = (_history[0].Title, _history[0].Artist, c.Art);
            return;
        }
        _historyKey = key;
        _history.RemoveAll(h => h.Title == c.Media.Title && h.Artist == c.Media.Artist);
        _history.Insert(0, (c.Media.Title, c.Media.Artist, c.Art));
        if (_history.Count > 4) _history.RemoveAt(4);
    }

    private Color Tint(VisualContext c)
    {
        if (!ReferenceEquals(_tintArt, c.Art) || _tintArt == null)
        {
            _tintArt = c.Art;
            _tint = (c.Art != null ? Palette.FromArt(c.Art) : c.Palette)[0];
        }
        return _tint;
    }

    /// <summary>
    /// Rueda de canción (como en Weyv): disco grande cortado por la izquierda con la portada impresa, el título
    /// en curva, centro gris con anillo claro y halo del color de la portada. A la derecha, en arco, la canción
    /// actual ("SONANDO") y las anteriores con sus portadas.
    /// </summary>
    private void RenderWheel(DrawingContext dc, VisualContext c)
    {
        TrackHistory(c);
        double w = c.Width, h = c.Height;
        double R = Math.Min(h * 0.43, w * 0.42);
        var center = new Point(w * 0.19, h * 0.5);
        Color tint = Tint(c);

        var halo = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(tint, 0.75 + c.Audio.Bass * 0.2), 0.7),
                new(Palette.WithAlpha(tint, 0.25), 0.82),
                new(Palette.WithAlpha(tint, 0), 1),
            });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, R * 1.35, R * 1.35);

        DrawDisc(dc, c, center, R, printed: true, curvedTitle: true, grayHub: true);
        DrawWheelList(dc, c, center, R, tint);
    }

    private void DrawWheelList(DrawingContext dc, VisualContext c, Point center, double R, Color tint)
    {
        if (_history.Count == 0) return;
        double[] angles = { -36, -13, 10, 32 };
        double ring = R * 1.17;
        for (int i = 0; i < _history.Count && i < angles.Length; i++)
        {
            var item = _history[i];
            double ang = angles[i] * Math.PI / 180;
            var p = new Point(center.X + Math.Cos(ang) * ring, center.Y + Math.Sin(ang) * ring);
            bool now = i == 0;
            double k = now ? 1 : 0.8;
            double alpha = now ? 1 : Math.Max(0.35, 0.85 - i * 0.2);
            double thumb = R * 0.3 * k;
            double maxText = Math.Max(30, c.Width - p.X - thumb - 14);

            dc.PushTransform(new RotateTransform(angles[i] * 0.45, p.X, p.Y));
            dc.PushOpacity(alpha);
            var tr = new Rect(p.X, p.Y - thumb / 2, thumb, thumb);
            dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.4), null, new Rect(tr.X + 2, tr.Y + 3, thumb, thumb), 4, 4);
            dc.PushClip(new RectangleGeometry(tr, 4, 4));
            if (item.Art != null) dc.DrawImage(item.Art, tr);
            else dc.DrawRectangle(Paint.Brush(c.Palette[2]), null, tr);
            dc.Pop();

            double tx = tr.Right + R * 0.06;
            double ts = Math.Max(10, R * 0.11 * k);
            var title = Paint.Text(item.Title, ts, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold, maxWidth: maxText);
            var artist = Paint.Text(item.Artist, ts * 0.72, Paint.Brush(Colors.White, 0.7), c.PixelsPerDip, maxWidth: maxText);
            double ty = p.Y - (title.Height + artist.Height) / 2;
            if (now)
            {
                var tag = Paint.Text("SONANDO", ts * 0.5, Paint.Brush(Palette.Lerp(tint, Colors.White, 0.2)), c.PixelsPerDip, FontWeights.Black);
                dc.DrawText(tag, new Point(tx, ty - tag.Height));
            }
            dc.DrawGeometry(Paint.Brush(Colors.Black, 0.5), null, title.BuildGeometry(new Point(tx + 1.2, ty + 1.2)));
            dc.DrawText(title, new Point(tx, ty));
            dc.DrawText(artist, new Point(tx, ty + title.Height));
            dc.Pop();
            dc.Pop();
        }
    }

    // ---- Caja de CD con la portada y el disco asomando, título a la derecha ----

    private void RenderCase(DrawingContext dc, VisualContext c)
    {
        double h = c.Height, w = c.Width;
        double box = Math.Min(h - 16, w * 0.42);
        double R = box * 0.47;
        var caseRect = new Rect(8, (h - box) / 2, box, box);
        var discCenter = new Point(caseRect.X + box / 2 + box * 0.42 * _slide, caseRect.Y + box / 2);

        // El disco va detrás de la caja.
        DrawDisc(dc, c, discCenter, R, printed: true);

        // Caja: tapa con la portada, bisagra a la izquierda y plástico con reflejo.
        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.45), null, new Rect(caseRect.X + 5, caseRect.Y + 8, box, box), 4, 4);
        dc.DrawRoundedRectangle(Paint.Brush(Color.FromRgb(0x12, 0x12, 0x18)), null, caseRect, 4, 4);
        var cover = new Rect(caseRect.X + box * 0.09, caseRect.Y + box * 0.03, box * 0.88, box * 0.94);
        if (c.Art != null) dc.DrawImage(c.Art, cover);
        else
        {
            var g = new LinearGradientBrush(c.Palette[2], c.Palette[0], 45);
            g.Freeze();
            dc.DrawRectangle(g, null, cover);
        }
        var hinge = new Rect(caseRect.X, caseRect.Y, box * 0.08, box);
        var hingeBrush = new LinearGradientBrush(Color.FromArgb(0xF0, 0x2A, 0x2C, 0x34), Color.FromArgb(0xF0, 0x10, 0x10, 0x16), 0);
        hingeBrush.Freeze();
        dc.DrawRectangle(hingeBrush, null, hinge);
        for (int i = 1; i < 12; i++)
            dc.DrawRectangle(Paint.Brush(Colors.White, 0.08), null, new Rect(hinge.X + 2, hinge.Y + box * i / 12, hinge.Width - 4, 1));
        var plastic = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(Colors.White, 0.18), 0),
                new(Palette.WithAlpha(Colors.White, 0.04), 0.35),
                new(Colors.Transparent, 0.6),
                new(Palette.WithAlpha(Colors.White, 0.06), 1),
            }, new Point(0, 0), new Point(1, 1));
        plastic.Freeze();
        dc.DrawRoundedRectangle(plastic, Paint.Pen(Colors.White, 0.28, 1.2), caseRect, 4, 4);

        double textX = discCenter.X + R + 24;
        DrawSongText(dc, c, textX, h / 2, w - textX - 10, Math.Clamp(h * 0.09, 14, 28));
    }
}

/// <summary>Título en un letrero de neón que parpadea.</summary>
internal sealed class NeonEffect : Effect
{
    private string? _cachedKey;
    private Geometry? _titleGeo;
    private Geometry? _artistGeo;
    private Rect _frame;
    private double _flicker = 1;
    private double _flickerTime;
    private double _frameFlicker = 1;
    private static readonly string[] NeonModes = { "Título grande", "Con marco", "Sin marco" };
    public override string[] Modes => NeonModes;
    private Geometry? _bigGeo;
    private string? _bigKey;

    public override bool ShowsMediaInfo => true;

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        _flickerTime -= c.Dt;
        bool trigger = c.Rng.NextDouble() < c.Dt * 0.25 || (a.Beat && c.Rng.NextDouble() < 0.3);
        if (_flickerTime <= 0 && trigger) _flickerTime = c.Rand(0.04, 0.16);
        double target = _flickerTime > 0 ? c.Rand(0.15, 0.55) : 0.82 + a.Bass * 0.18;
        _flicker += (target - _flicker) * (_flickerTime > 0 ? 1 : 1 - Math.Exp(-c.Dt * 12));
        _frameFlicker = c.Rng.NextDouble() < c.Dt * 0.1 ? 0.3 : Math.Min(1, _frameFlicker + c.Dt * 4);
    }

    private void Build(VisualContext c)
    {
        string title = c.Title.Length > 32 ? c.Title[..31] + "…" : c.Title;
        string key = $"{title}|{c.Artist}|{c.Width:0}|{c.Height:0}";
        if (key == _cachedKey) return;
        _cachedKey = key;

        double size = Math.Min(c.Height * 0.3, c.Width * 0.85 / Math.Max(4, title.Length * 0.55));
        var t = Paint.Text(title, size, Brushes.White, c.PixelsPerDip, FontWeights.SemiBold, "Bahnschrift");
        var ar = Paint.Text(c.Artist, size * 0.42, Brushes.White, c.PixelsPerDip, FontWeights.Normal, "Bahnschrift");
        double blockH = t.Height + (c.Artist.Length > 0 ? ar.Height + size * 0.1 : 0);
        double y = (c.Height - blockH) / 2;
        _titleGeo = t.BuildGeometry(new Point((c.Width - t.Width) / 2, y));
        _artistGeo = c.Artist.Length > 0 ? ar.BuildGeometry(new Point((c.Width - ar.Width) / 2, y + t.Height + size * 0.1)) : null;
        _titleGeo.Freeze();
        _artistGeo?.Freeze();
        double fw = Math.Max(t.Width, ar.Width) + size * 0.9;
        _frame = new Rect((c.Width - fw) / 2, y - size * 0.35, fw, blockH + size * 0.7);
    }

    /// <summary>
    /// "♪ TÍTULO" en mayúsculas, letra condensada, blanco con brillo frío. Si no cabe en una línea
    /// se parte en dos líneas centradas en vez de recortarse.
    /// </summary>
    private void RenderBig(DrawingContext dc, VisualContext c)
    {
        string title = "♪ " + c.Title.ToUpperInvariant();
        string key = $"{title}|{c.Width:0}|{c.Height:0}";
        if (key != _bigKey)
        {
            _bigKey = key;
            const string family = "Bahnschrift SemiBold Condensed, Bahnschrift, Segoe UI";
            double maxW = c.Width * 0.94;
            double size = c.Height * 0.4;
            FormattedText Make(string s, double sz) =>
                Paint.Text(s, sz, Brushes.White, c.PixelsPerDip, FontWeights.SemiBold, family);

            var lines = new System.Collections.Generic.List<string> { title };
            if (Make(title, size).Width > maxW)
            {
                // Dos líneas: el corte que deja las dos lo más parejas posible.
                var words = title.Split(' ');
                double best = double.MaxValue;
                for (int i = 1; i < words.Length; i++)
                {
                    string first = string.Join(' ', words[..i]), second = string.Join(' ', words[i..]);
                    double wmax = Math.Max(Make(first, size).Width, Make(second, size).Width);
                    if (wmax < best) { best = wmax; lines = new() { first, second }; }
                }
                double widest = lines.Max(l => Make(l, size).Width);
                if (widest > maxW) size *= maxW / widest;
            }
            double lineH = size * 1.12;
            double y = (c.Height - lineH * lines.Count) / 2;
            var group = new GeometryGroup();
            foreach (var l in lines)
            {
                var ft = Make(l, size);
                group.Children.Add(ft.BuildGeometry(new Point((c.Width - ft.Width) / 2, y + (lineH - ft.Height) / 2)));
                y += lineH;
            }
            group.Freeze();
            _bigGeo = group;
            _bloomWide = _bloomTight = null;
        }
        if (_bigGeo == null) return;
        var glow = Palette.Lerp(c.Palette[2], Color.FromRgb(0xC8, 0xDC, 0xFF), 0.55);
        if (_bloomWide == null || _bloomGlow != glow)
        {
            // El resplandor se difumina una sola vez (al cambiar de canción o de tamaño) y se reutiliza.
            _bloomGlow = glow;
            double size = _bigGeo.Bounds.Height;
            _bloomWide = Bloom(_bigGeo, c.Width, c.Height, Math.Clamp(size * 0.22, 14, 60), glow, 0.25);
            _bloomTight = Bloom(_bigGeo, c.Width, c.Height, Math.Clamp(size * 0.05, 4, 14), Palette.Lerp(glow, Colors.White, 0.5), 0.5);
        }
        // Brillo estable con un parpadeo suave de vez en cuando, como un tubo de neón real.
        double b = 0.72 + 0.28 * Math.Clamp(_flicker, 0, 1);
        var full = new Rect(0, 0, c.Width, c.Height);
        dc.PushOpacity(0.85 * b);
        dc.DrawImage(_bloomWide, full);
        dc.Pop();
        dc.PushOpacity(b);
        dc.DrawImage(_bloomTight, full);
        dc.Pop();
        dc.DrawGeometry(Paint.Brush(Color.FromRgb(0xFB, 0xFC, 0xFF), 0.75 + 0.25 * b), null, _bigGeo);
    }

    private ImageSource? _bloomWide, _bloomTight;
    private Color _bloomGlow;

    /// <summary>La forma del texto difuminada, dibujada a media resolución (el brillo no necesita más).</summary>
    private static ImageSource Bloom(Geometry g, double w, double h, double radius, Color col, double k)
    {
        var brush = new SolidColorBrush(col);
        brush.Freeze();
        var dv = new DrawingVisual
        {
            Effect = new System.Windows.Media.Effects.BlurEffect
            {
                Radius = Math.Max(1, radius * k),
                KernelType = System.Windows.Media.Effects.KernelType.Gaussian,
                RenderingBias = System.Windows.Media.Effects.RenderingBias.Quality,
            },
        };
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w * k, h * k));
            dc.PushTransform(new ScaleTransform(k, k));
            dc.DrawGeometry(brush, new Pen(brush, radius * 0.18), g);
            dc.Pop();
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(w * k)), Math.Max(1, (int)Math.Ceiling(h * k)), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        if (Mode == 0)
        {
            RenderBig(dc, c);
            return;
        }
        Build(c);
        Color main = c.Palette[3];
        Color second = c.Palette[0];
        Color tube = c.Palette[2];

        var frameGeo = new RectangleGeometry(_frame, 18, 18);
        frameGeo.Freeze();
        if (Mode == 1) NeonStroke(dc, frameGeo, tube, _frameFlicker * 0.8, 2.5);
        if (_titleGeo != null) NeonStroke(dc, _titleGeo, main, _flicker, 2);
        if (_artistGeo != null) NeonStroke(dc, _artistGeo, second, Math.Min(1, _flicker + 0.15), 1.4);
    }

    private static void NeonStroke(DrawingContext dc, Geometry g, Color col, double bright, double core)
    {
        dc.DrawGeometry(null, Paint.Pen(col, 0.05 * bright, core * 9), g);
        dc.DrawGeometry(null, Paint.Pen(col, 0.12 * bright, core * 5), g);
        dc.DrawGeometry(null, Paint.Pen(col, 0.35 * bright, core * 2.4), g);
        dc.DrawGeometry(null, Paint.Pen(Palette.Lerp(col, Colors.White, 0.65), Math.Min(1, 0.3 + bright), core), g);
    }
}
