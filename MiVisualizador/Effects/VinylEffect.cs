using System;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>
/// Tocadiscos: base con acabado metálico, plato con marcas de velocidad, disco con surcos finos y
/// reflejo fijo (así se nota el giro), portada en la etiqueta y brazo que baja al sonar y se aparta en pausa.
/// Gira a 33⅓ rpm reales; los surcos brillan con el ritmo.
/// </summary>
internal sealed class VinylEffect : Effect
{
    private const double Rpm = 33.333;
    private static readonly string[] ModeNames = { "Tocadiscos", "Solo disco", "Vinilo de color", "Tocadiscos con base" };

    private double _angle;
    private double _spin;          // 0 parado … 1 a velocidad
    private double _arm;           // 0 apartado … 1 sobre el disco
    private double _bands0, _bands1, _bands2;
    private Size _cacheSize;
    private Palette? _cachePalette;
    private int _cacheMode = -1;
    private Drawing? _record;      // cuerpo del disco con surcos (simétrico, se cachea)

    public override string[] Modes => ModeNames;
    public override bool ShowsMediaInfo => Mode == 3;

    public override void Update(VisualContext c)
    {
        var a = c.Audio;
        bool playing = c.Media?.IsPlaying ?? a.HasSignal;
        _spin += ((playing ? 1 : 0) - _spin) * (1 - Math.Exp(-c.Dt * (playing ? 1.6 : 0.9)));
        _arm += ((playing ? 1 : 0) - _arm) * (1 - Math.Exp(-c.Dt * 2.2));
        _angle = (_angle + _spin * Rpm * 6 * c.Dt) % 360;

        double up = 1 - Math.Exp(-c.Dt * 18), down = 1 - Math.Exp(-c.Dt * 4);
        _bands0 += (a.Bass - _bands0) * (a.Bass > _bands0 ? up : down);
        _bands1 += (a.Mid - _bands1) * (a.Mid > _bands1 ? up : down);
        _bands2 += (a.Treble - _bands2) * (a.Treble > _bands2 ? up : down);
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double w = c.Width, h = c.Height;
        if (Mode != 3)
        {
            RenderGlow(dc, c, w, h);
            return;
        }

        // Proporciones del tocadiscos: la base es casi cuadrada y el texto va a la derecha.
        double baseH = h - 8;
        double baseW = Math.Min(baseH * 1.22, w * 0.62);
        baseH = Math.Min(baseH, baseW / 1.22);
        var plinth = new Rect(4, (h - baseH) / 2, baseW, baseH);
        DrawPlinth(dc, c, plinth);

        double R = plinth.Height * 0.43;
        var center = new Point(plinth.X + plinth.Height * 0.5, plinth.Y + plinth.Height / 2);
        DrawPlatter(dc, c, center, R);
        DrawRecord(dc, c, center, R * 0.93);
        DrawTonearm(dc, c, plinth, center, R);

        double textX = plinth.Right + 22;
        DrawSide(dc, c, textX, h, w - textX - 8);
    }

    // ---------------------------------------------------------------------------------------------
    //  Base, plato y brazo
    // ---------------------------------------------------------------------------------------------

    private static void DrawPlinth(DrawingContext dc, VisualContext c, Rect r)
    {
        double rad = r.Height * 0.06;
        dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.45), null, new Rect(r.X + 5, r.Y + 8, r.Width, r.Height), rad, rad);
        var body = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(0x2E, 0x2D, 0x36), 0),
                new(Color.FromRgb(0x1B, 0x1A, 0x22), 0.55),
                new(Color.FromRgb(0x13, 0x12, 0x18), 1),
            }, new Point(0, 0), new Point(0.3, 1));
        body.Freeze();
        dc.DrawRoundedRectangle(body, Paint.Pen(Colors.White, 0.16, 1.2), r, rad, rad);
        // Filo de luz arriba, como aluminio cepillado.
        dc.DrawRoundedRectangle(Paint.Brush(Colors.White, 0.07), null, new Rect(r.X + rad, r.Y + 2, r.Width - rad * 2, 2), 1, 1);

        // Piloto de encendido que respira con el bajo y botón de velocidad.
        double s = r.Height;
        var led = new Point(r.X + s * 0.08, r.Bottom - s * 0.07);
        Color ledCol = c.Palette[0];
        double pulse = 0.55 + c.Audio.BeatPulse * 0.45;
        dc.DrawEllipse(Paint.Brush(ledCol, 0.25 * pulse), null, led, s * 0.028, s * 0.028);
        dc.DrawEllipse(Paint.Brush(ledCol, pulse), null, led, s * 0.011, s * 0.011);
        var rpm = Paint.Text("33⅓", s * 0.035, Paint.Brush(Colors.White, 0.55), c.PixelsPerDip, FontWeights.SemiBold);
        dc.DrawText(rpm, new Point(led.X + s * 0.04, led.Y - rpm.Height / 2));
    }

    private void DrawPlatter(DrawingContext dc, VisualContext c, Point center, double R)
    {
        var metal = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromRgb(0x5A, 0x5C, 0x66), 0.86),
                new(Color.FromRgb(0xB8, 0xBC, 0xC6), 0.93),
                new(Color.FromRgb(0x6C, 0x6E, 0x78), 1),
            });
        metal.Freeze();
        dc.DrawEllipse(Paint.Brush(Colors.Black, 0.5), null, new Point(center.X + 3, center.Y + 5), R, R);
        dc.DrawEllipse(metal, Paint.Pen(Colors.Black, 0.6, 1), center, R, R);

        // Marcas estroboscópicas en el borde del plato (giran con él).
        dc.PushTransform(new RotateTransform(_angle, center.X, center.Y));
        var dot = Paint.Brush(Color.FromRgb(0x2A, 0x2B, 0x32));
        for (int i = 0; i < 72; i++)
        {
            double ang = i * Math.PI * 2 / 72;
            var p = new Point(center.X + Math.Cos(ang) * R * 0.965, center.Y + Math.Sin(ang) * R * 0.965);
            dc.DrawEllipse(dot, null, p, R * 0.009, R * 0.009);
        }
        dc.Pop();
    }

    private void DrawTonearm(DrawingContext dc, VisualContext c, Rect plinth, Point center, double R)
    {
        double s = plinth.Height;
        var pivot = new Point(plinth.Right - s * 0.16, plinth.Y + s * 0.2);

        // Ángulo: apartado a la derecha en pausa; sobre el disco al sonar, avanzando muy poco a poco.
        double rest = 8, play = 31 + (_angle / 360.0) * 0.0; // el avance real es imperceptible; queda fijo
        double angDeg = rest + (play - rest) * Ease(_arm) + Math.Sin(c.Time * 2.1) * 0.25 * _arm;
        double ang = angDeg * Math.PI / 180;
        double len = s * 0.62;
        var dir = new Vector(-Math.Sin(ang), Math.Cos(ang));     // 0° = recto hacia abajo
        var head = pivot + dir * len;
        var back = pivot - dir * s * 0.1;

        // Sombra del brazo sobre el disco.
        var off = new Vector(4, 7);
        dc.DrawLine(Paint.Pen(Colors.Black, 0.35, s * 0.022), pivot + off, head + off);

        // Base del pivote.
        dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x1E, 0x1E, 0x25)), Paint.Pen(Colors.White, 0.2, 1), pivot, s * 0.075, s * 0.075);
        var cap = new RadialGradientBrush(Color.FromRgb(0xE2, 0xE4, 0xEA), Color.FromRgb(0x7C, 0x80, 0x8A)) { GradientOrigin = new Point(0.35, 0.3) };
        cap.Freeze();
        dc.DrawEllipse(cap, null, pivot, s * 0.045, s * 0.045);

        // Contrapeso.
        var weight = new LinearGradientBrush(Color.FromRgb(0x9A, 0x9E, 0xA8), Color.FromRgb(0x4A, 0x4C, 0x55), 0);
        weight.Freeze();
        dc.DrawLine(new Pen(weight, s * 0.055) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, back, pivot - dir * s * 0.05);

        // Tubo del brazo.
        var tube = new LinearGradientBrush(Color.FromRgb(0xF0, 0xF2, 0xF6), Color.FromRgb(0x8A, 0x8E, 0x98), 90);
        tube.Freeze();
        dc.DrawLine(new Pen(tube, s * 0.018) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, pivot, head);

        // Cápsula (headshell) girada un poco hacia dentro.
        dc.PushTransform(new RotateTransform(angDeg + 22, head.X, head.Y));
        var shell = new Rect(head.X - s * 0.028, head.Y - s * 0.01, s * 0.056, s * 0.085);
        dc.DrawRoundedRectangle(Paint.Brush(Color.FromRgb(0x2A, 0x2A, 0x32)), Paint.Pen(Colors.White, 0.3, 1), shell, 2, 2);
        dc.DrawRectangle(Paint.Brush(c.Palette[3], 0.9), null, new Rect(shell.X + shell.Width * 0.2, shell.Bottom - shell.Height * 0.25, shell.Width * 0.6, shell.Height * 0.12));
        dc.Pop();
    }

    // ---------------------------------------------------------------------------------------------
    //  Disco
    // ---------------------------------------------------------------------------------------------

    private void DrawRecord(DrawingContext dc, VisualContext c, Point center, double R)
    {
        if (R < 10) return;
        bool colored = false;
        EnsureRecord(c, R, colored);

        // El cuerpo es simétrico: se dibuja trasladado; solo la etiqueta necesita girar.
        dc.PushTransform(new TranslateTransform(center.X, center.Y));
        dc.DrawDrawing(_record);
        dc.Pop();

        // Bandas de surcos que brillan con graves, medios y agudos.
        DrawBand(dc, center, R * 0.88, R * 0.97, c.Palette[0], _bands0);
        DrawBand(dc, center, R * 0.66, R * 0.80, c.Palette[2], _bands1);
        DrawBand(dc, center, R * 0.45, R * 0.58, c.Palette[3], _bands2);

        // Reflejo fijo: dos cuñas de luz opuestas (como la luz de una lámpara sobre el vinilo).
        DrawSheen(dc, center, R, -35, colored ? 0.22 : 0.16);
        DrawSheen(dc, center, R, 145, colored ? 0.14 : 0.09);

        // Etiqueta con la portada (gira).
        double label = R * 0.34;
        dc.PushTransform(new RotateTransform(_angle, center.X, center.Y));
        DrawArtCircle(dc, c, center, label);
        dc.DrawEllipse(null, Paint.Pen(Colors.Black, 0.4, Math.Max(1, R * 0.012)), center, label, label);
        dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.18, 1), center, label * 0.82, label * 0.82);
        // Marca en la etiqueta para que el giro se note aun con portadas lisas.
        dc.DrawEllipse(Paint.Brush(Colors.White, 0.75), null, new Point(center.X, center.Y - label * 0.62), Math.Max(1.5, R * 0.012), Math.Max(1.5, R * 0.012));
        dc.Pop();

        // Eje central metálico.
        var spindle = new RadialGradientBrush(Color.FromRgb(0xF2, 0xF3, 0xF6), Color.FromRgb(0x70, 0x74, 0x7E)) { GradientOrigin = new Point(0.35, 0.3) };
        spindle.Freeze();
        dc.DrawEllipse(spindle, Paint.Pen(Colors.Black, 0.4, 0.8), center, R * 0.028, R * 0.028);
    }

    private void EnsureRecord(VisualContext c, double R, bool colored)
    {
        var size = new Size(Math.Round(R), 0);
        if (_record != null && _cacheSize == size && _cacheMode == Mode && ReferenceEquals(_cachePalette, c.Palette)) return;
        _cacheSize = size;
        _cacheMode = Mode;
        _cachePalette = c.Palette;

        var group = new DrawingGroup();
        using (var g = group.Open())
        {
            var o = new Point(0, 0);
            g.DrawEllipse(Paint.Brush(Colors.Black, 0.45), null, new Point(4, 7), R, R);
            Brush body;
            if (colored)
            {
                var col = c.Palette[2];
                var b = new RadialGradientBrush(
                    new GradientStopCollection
                    {
                        new(Palette.WithAlpha(Palette.Lerp(col, Colors.White, 0.25), 0.92), 0.3),
                        new(Palette.WithAlpha(col, 0.88), 0.8),
                        new(Palette.WithAlpha(Palette.Lerp(col, Colors.Black, 0.35), 0.95), 1),
                    });
                b.Freeze();
                body = b;
            }
            else
            {
                var b = new RadialGradientBrush(
                    new GradientStopCollection
                    {
                        new(Color.FromRgb(0x1C, 0x1B, 0x21), 0.3),
                        new(Color.FromRgb(0x0D, 0x0C, 0x11), 0.85),
                        new(Color.FromRgb(0x17, 0x16, 0x1C), 0.97),
                        new(Color.FromRgb(0x05, 0x05, 0x07), 1),
                    });
                b.Freeze();
                body = b;
            }
            g.DrawEllipse(body, Paint.Pen(Colors.Black, 0.8, Math.Max(1, R * 0.008)), o, R, R);

            // Surcos: muchas líneas finas con intensidad irregular; zonas lisas entre "pistas".
            var rnd = new Random(7);
            int grooves = (int)Math.Clamp(R * 0.6, 40, 140);
            for (int i = 0; i < grooves; i++)
            {
                double f = (double)i / grooves;
                double rr = R * (0.38 + 0.585 * f);
                bool gap = Math.Abs(f - 0.28) < 0.012 || Math.Abs(f - 0.55) < 0.012 || Math.Abs(f - 0.8) < 0.012;
                double alpha = gap ? 0.0 : 0.035 + rnd.NextDouble() * 0.05;
                if (alpha > 0) g.DrawEllipse(null, Paint.Pen(colored ? Colors.Black : Colors.White, colored ? alpha * 1.6 : alpha, 0.7), o, rr, rr);
            }
            // Separaciones entre pistas, un poco más brillantes.
            foreach (double f in new[] { 0.28, 0.55, 0.8 })
                g.DrawEllipse(null, Paint.Pen(colored ? Colors.White : Colors.White, colored ? 0.18 : 0.09, 1.2), o, R * (0.38 + 0.585 * f), R * (0.38 + 0.585 * f));
            // Zona lisa alrededor de la etiqueta.
            g.DrawEllipse(null, Paint.Pen(Colors.White, colored ? 0.15 : 0.06, 2), o, R * 0.37, R * 0.37);
        }
        group.Freeze();
        _record = group;
    }

    private static void DrawBand(DrawingContext dc, Point c, double r0, double r1, Color col, double level)
    {
        if (level < 0.04) return;
        double mid = (r0 + r1) / 2, th = r1 - r0;
        // Destello fino en el borde de la banda, no un anillo sólido.
        double a = Math.Min(0.22, level * 0.22);
        dc.DrawEllipse(null, Paint.Pen(col, a * 0.5, th * 0.6), c, mid, mid);
        dc.DrawEllipse(null, Paint.Pen(Palette.Lerp(col, Colors.White, 0.3), a, 1.2), c, r1 - th * 0.15, r1 - th * 0.15);
    }

    private static void DrawSheen(DrawingContext dc, Point c, double R, double angleDeg, double strength)
    {
        double a0 = (angleDeg - 22) * Math.PI / 180, a1 = (angleDeg + 22) * Math.PI / 180;
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(c, true, true);
            ctx.LineTo(new Point(c.X + Math.Cos(a0) * R, c.Y + Math.Sin(a0) * R), false, false);
            ctx.ArcTo(new Point(c.X + Math.Cos(a1) * R, c.Y + Math.Sin(a1) * R), new Size(R, R), 0, false, SweepDirection.Clockwise, false, false);
        }
        g.Freeze();
        var brush = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Colors.Transparent, 0.36),
                new(Palette.WithAlpha(Colors.White, strength), 0.62),
                new(Palette.WithAlpha(Colors.White, strength * 0.4), 0.9),
                new(Colors.Transparent, 1),
            })
        { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5, MappingMode = BrushMappingMode.RelativeToBoundingBox };
        // El degradado debe ir centrado en el disco, no en la cuña: se usa un pincel absoluto.
        var abs = new RadialGradientBrush(brush.GradientStops)
        {
            MappingMode = BrushMappingMode.Absolute,
            Center = c, GradientOrigin = c, RadiusX = R, RadiusY = R,
        };
        abs.Freeze();
        dc.DrawGeometry(abs, null, g);
    }

    // ---------------------------------------------------------------------------------------------
    //  Texto a la derecha
    // ---------------------------------------------------------------------------------------------

    private void DrawSide(DrawingContext dc, VisualContext c, double x, double h, double w)
    {
        if (w < 90) return;
        double size = Math.Clamp(h * 0.1, 14, 30);
        var title = Paint.Text(c.Title, size, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold, maxWidth: w);
        var artist = Paint.Text(c.Artist, size * 0.62, Paint.Brush(Colors.White, 0.7), c.PixelsPerDip, maxWidth: w);
        var tag = Paint.Text((c.Media?.IsPlaying ?? false) ? "33⅓ RPM · SONANDO" : "33⅓ RPM · EN PAUSA", size * 0.4,
            Paint.Brush(c.Palette[0], 0.9), c.PixelsPerDip, FontWeights.Bold, maxWidth: w);
        double total = tag.Height + title.Height + artist.Height + size * 1.4;
        double y = (h - total) / 2;
        dc.DrawText(tag, new Point(x, y));
        y += tag.Height + 4;
        dc.DrawGeometry(Paint.Brush(Colors.Black, 0.45), null, title.BuildGeometry(new Point(x + 1.5, y + 1.5)));
        dc.DrawText(title, new Point(x, y));
        y += title.Height;
        dc.DrawText(artist, new Point(x, y));
        y += artist.Height + size * 0.5;

        // Onda pequeña de la música bajo el texto.
        int n = 48;
        double ww = Math.Min(w, 360), mid = y + size * 0.45, amp = size * 0.4;
        var pts = new Point[n];
        for (int i = 0; i < n; i++)
        {
            double v = c.Audio.Bars[i * AudioFrame.BarCount / n];
            pts[i] = new Point(x + ww * i / (n - 1), mid - v * amp * (i % 2 == 0 ? 1 : -1));
        }
        var line = Paint.Poly(pts, n, false, false);
        var grad = new LinearGradientBrush(c.Palette[0], c.Palette[3], 0);
        grad.Freeze();
        dc.DrawGeometry(null, new Pen(grad, 1.6) { LineJoin = PenLineJoin.Round }, line);
    }

    private static double Ease(double t) => t * t * (3 - 2 * t);

    // =============================================================================================
    //  Estilo principal: disco negro grande con halo del color de la portada, surcos en bandas de
    //  anillos cortados que brillan con la música, portada en el centro y brazo fino con bola cromada.
    // =============================================================================================

    private object? _ringsKey;
    private Geometry? _ringsFaint;
    private Geometry?[] _ringsBand = new Geometry?[6];
    private BitmapSourceKey? _tintKey;
    private Color _tint = Colors.White;

    private sealed record BitmapSourceKey(object? Art, Palette Pal);

    private Color CoverTint(VisualContext c)
    {
        var key = new BitmapSourceKey(c.Art, c.Palette);
        if (_tintKey == key) return _tint;
        _tintKey = key;
        var p = c.Art != null ? Palette.FromArt(c.Art) : c.Palette;
        _tint = p[0];
        return _tint;
    }

    private void EnsureRings(double R)
    {
        double key = Math.Round(R);
        if (_ringsKey is double k && k == key && _ringsFaint != null) return;
        _ringsKey = key;
        var rnd = new Random(11);

        var faint = new StreamGeometry();
        using (var g = faint.Open())
        {
            for (int i = 0; i < 70; i++)
            {
                double rr = R * (0.40 + 0.57 * i / 70.0);
                Circle(g, rr);
            }
        }
        faint.Freeze();
        _ringsFaint = faint;

        // Seis bandas; cada una con varios anillos partidos en arcos de largo y hueco al azar.
        for (int b = 0; b < 6; b++)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                // Bandas anchas separadas por huecos negros, como en un disco con varias pistas.
                double r0 = R * (0.42 + b * 0.093), r1 = r0 + R * 0.056;
                for (int ring = 0; ring < 8; ring++)
                {
                    double rr = r0 + (r1 - r0) * ring / 7.0;
                    double a = rnd.NextDouble() * Math.PI * 2;
                    double end = a + Math.PI * 2;
                    while (a < end - 0.05)
                    {
                        double len = 1.2 + rnd.NextDouble() * 3.5;
                        double gap = rnd.NextDouble() < 0.75 ? 0.03 + rnd.NextDouble() * 0.06 : 0.25 + rnd.NextDouble() * 0.5;
                        double a2 = Math.Min(end - 0.02, a + len);
                        Arc(g, rr, a, a2);
                        a = a2 + gap;
                    }
                }
            }
            geo.Freeze();
            _ringsBand[b] = geo;
        }
    }

    private static void Circle(StreamGeometryContext g, double r)
    {
        g.BeginFigure(new Point(r, 0), false, true);
        g.ArcTo(new Point(-r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
        g.ArcTo(new Point(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
    }

    private static void Arc(StreamGeometryContext g, double r, double a0, double a1)
    {
        g.BeginFigure(new Point(Math.Cos(a0) * r, Math.Sin(a0) * r), false, false);
        g.ArcTo(new Point(Math.Cos(a1) * r, Math.Sin(a1) * r), new Size(r, r), 0, a1 - a0 > Math.PI, SweepDirection.Clockwise, true, false);
    }

    private void RenderGlow(DrawingContext dc, VisualContext c, double w, double h)
    {
        bool withArm = Mode != 1;
        double R = withArm ? Math.Min(h * 0.42, w * 0.38) : Math.Min(w, h) / 2 * 0.86;
        var center = withArm ? new Point(w * 0.44, h * 0.5) : new Point(w / 2, h / 2);
        Color tint = CoverTint(c);
        Color groove = Palette.Lerp(Palette.Lerp(tint, Color.FromRgb(0xB8, 0xF0, 0x90), 0.25), Colors.White, 0.35);
        var a = c.Audio;

        // Halo del color de la portada.
        var halo = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Palette.WithAlpha(tint, 0.8 + a.Bass * 0.2), 0.7),
                new(Palette.WithAlpha(tint, 0.3), 0.82),
                new(Palette.WithAlpha(tint, 0), 1),
            });
        halo.Freeze();
        dc.DrawEllipse(halo, null, center, R * 1.34, R * 1.34);

        // Cuerpo del disco.
        Brush body;
        if (Mode == 2)
        {
            var b = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(Palette.WithAlpha(Palette.Lerp(tint, Colors.White, 0.2), 0.95), 0.35),
                    new(Palette.WithAlpha(tint, 0.92), 0.85),
                    new(Palette.WithAlpha(Palette.Lerp(tint, Colors.Black, 0.4), 0.96), 1),
                });
            b.Freeze();
            body = b;
        }
        else
        {
            var b = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0x22, 0x22, 0x26), 0.35),
                    new(Color.FromRgb(0x12, 0x12, 0x15), 0.8),
                    new(Color.FromRgb(0x1C, 0x1C, 0x20), 0.97),
                    new(Color.FromRgb(0x08, 0x08, 0x0A), 1),
                });
            b.Freeze();
            body = b;
        }
        dc.DrawEllipse(body, Paint.Pen(Colors.Black, 0.9, Math.Max(1.5, R * 0.012)), center, R, R);

        // Surcos: base tenue y bandas de arcos que giran con el disco y brillan con la música.
        EnsureRings(R);
        dc.PushTransform(new TranslateTransform(center.X, center.Y));
        dc.PushTransform(new RotateTransform(_angle));
        dc.DrawGeometry(null, Paint.Pen(Mode == 2 ? Colors.Black : Colors.White, Mode == 2 ? 0.12 : 0.05, 0.7), _ringsFaint);
        double[] levels = { _bands2, _bands1 * 0.9 + _bands2 * 0.1, _bands1, _bands0 * 0.4 + _bands1 * 0.6, _bands0, _bands0 };
        for (int b = 0; b < 6; b++)
        {
            double lv = Math.Clamp(levels[b], 0, 1);
            double alpha = (Mode == 2 ? 0.3 : 0.55) + lv * 0.45;
            Color col = Mode == 2 ? Palette.Lerp(tint, Colors.White, 0.6) : groove;
            dc.DrawGeometry(null, Paint.Pen(col, Math.Min(1, alpha), 1.1), _ringsBand[b]);
        }
        dc.Pop();
        dc.Pop();

        // Reflejo fijo suave.
        DrawSheen(dc, center, R, -40, 0.07);
        DrawSheen(dc, center, R, 140, 0.05);

        // Portada en la etiqueta y eje.
        double label = R * 0.35;
        dc.PushTransform(new RotateTransform(_angle, center.X, center.Y));
        DrawArtCircle(dc, c, center, label);
        dc.Pop();
        dc.DrawEllipse(Paint.Brush(Color.FromRgb(0x0A, 0x0A, 0x0C)), null, center, R * 0.032, R * 0.032);
        dc.DrawEllipse(Paint.Brush(Colors.White, 0.6), null, new Point(center.X + R * 0.01, center.Y - R * 0.01), R * 0.008, R * 0.008);

        if (!withArm) return;

        // Brazo: bola cromada arriba a la derecha, tubo fino y cápsula pequeña sobre el disco.
        var ball = new Point(center.X + R * 1.08, center.Y - R * 0.78);
        double playAng = 0.0, restAng = -0.32;
        double ang = restAng + (playAng - restAng) * Ease(_arm);
        var tip0 = new Point(center.X + R * 0.48, center.Y + R * 0.55);
        var v = tip0 - ball;
        double cos = Math.Cos(ang), sin = Math.Sin(ang);
        var head = ball + new Vector(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);

        dc.DrawLine(Paint.Pen(Colors.Black, 0.35, R * 0.03), ball + new Vector(3, 6), head + new Vector(3, 6));
        var tube = new LinearGradientBrush(Color.FromRgb(0xF2, 0xF3, 0xF6), Color.FromRgb(0x8C, 0x90, 0x9A), 0);
        tube.Freeze();
        dc.DrawLine(new Pen(tube, Math.Max(2.5, R * 0.022)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, ball, head);

        var dir = head - ball;
        dir.Normalize();
        double deg = Math.Atan2(dir.Y, dir.X) * 180 / Math.PI;
        dc.PushTransform(new RotateTransform(deg + 90, head.X, head.Y));
        var shell = new Rect(head.X - R * 0.045, head.Y - R * 0.02, R * 0.09, R * 0.1);
        dc.DrawRoundedRectangle(Paint.Brush(Color.FromRgb(0x24, 0x24, 0x2A)), Paint.Pen(Colors.White, 0.35, 1), shell, 2, 2);
        dc.Pop();

        var chrome = new RadialGradientBrush(
            new GradientStopCollection
            {
                new(Colors.White, 0),
                new(Color.FromRgb(0xC8, 0xCA, 0xD0), 0.35),
                new(Color.FromRgb(0x7A, 0x7E, 0x88), 0.8),
                new(Color.FromRgb(0x50, 0x53, 0x5C), 1),
            })
        { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.45, 0.42) };
        chrome.Freeze();
        dc.DrawEllipse(Paint.Brush(Colors.Black, 0.35), null, ball + new Vector(3, 5), R * 0.105, R * 0.105);
        dc.DrawEllipse(chrome, null, ball, R * 0.105, R * 0.105);
    }
}