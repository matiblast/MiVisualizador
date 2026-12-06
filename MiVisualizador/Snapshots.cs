using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MiVisualizador.Effects;

namespace MiVisualizador;

/// <summary>
/// Modo de prueba: "MiVisualizador.dll --snapshots carpeta" dibuja cada efecto con audio simulado
/// y guarda un PNG por efecto. No toca el escritorio ni abre ventanas.
/// </summary>
internal static class Snapshots
{
    public static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var art = FakeArt();
        foreach (bool mood in new[] { false, true })
        foreach (var entry in EffectCatalog.All)
        {
            if (mood && entry.Id is not ("bars" or "orb" or "fluid")) continue;
            var ctx = new VisualContext
            {
                Audio = new AudioFrame(),
                Media = new MediaSnapshot("Canción de prueba", "Artista inventado", null, true),
                Art = art,
                PixelsPerDip = 1,
                Width = 1100,
                Height = 300,
            };
            ctx.Palette = mood ? Palette.FromArt(art) : Palette.Aurora;
            var effect = entry.Create();

            for (int f = 0; f < 150; f++)
            {
                ctx.Dt = 1 / 60.0;
                ctx.Time += ctx.Dt;
                Simulate(ctx.Audio, ctx.Time, f);
                effect.Update(ctx);
            }

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x23, 0x2B, 0x3A)), null, new Rect(0, 0, ctx.Width, ctx.Height));
                effect.Render(dc, ctx);
                if (entry.Id == "bars" && !mood) new EdgeGlowPreview(ctx).Draw(dc);
            }
            var rtb = new RenderTargetBitmap((int)ctx.Width, (int)ctx.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(folder, (mood ? "mood_" : "") + entry.Id + ".png"));
            enc.Save(fs);
        }
    }

    /// <summary>Prueba de Entornos: cada mundo tras 4 s de audio simulado (el mismo que la referencia de Weyv).</summary>
    public static void RunEnv(string folder, double w, double h)
    {
        Directory.CreateDirectory(folder);
        for (int m = 0; m < EnvironmentWidget.Moods.Length; m++)
        {
            var ctx = new VisualContext { Audio = new AudioFrame(), PixelsPerDip = 1, Width = w, Height = h, Palette = Palette.Aurora };
            var env = new EnvironmentWidget { Mode = m + 1, Preview = 1 };
            DrawingVisual dv = new();
            for (int n = 0; n < 240; n++)
            {
                double t = n / 60.0;
                int fs = n % 30;
                double beat = Math.Max(0, 1 - 0.055 * fs);
                var a = ctx.Audio;
                for (int i = 0; i < AudioFrame.BarCount; i++)
                    a.Bars[i] = Math.Min(1, (0.75 * Math.Exp(-i / 22.0) + 0.18 + 0.15 * Math.Sin(i * 0.5 + t * 3)) * (0.7 + 0.3 * beat));
                a.Volume = 0.5 + 0.2 * beat; a.Bass = 0.55 + 0.35 * beat; a.Mid = 0.4; a.Treble = 0.3;
                a.BeatPulse = beat; a.Beat = fs == 0; a.HasSignal = true;
                ctx.Dt = 1 / 60.0;
                ctx.Time += ctx.Dt;
                env.Update(ctx);
                dv = new DrawingVisual();
                using var dc = dv.RenderOpen();
                env.Render(dc, ctx, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var file = File.Create(Path.Combine(folder, "m_" + EnvironmentWidget.Moods[m].Scene + ".png"));
            enc.Save(file);
        }
    }

    /// <summary>Cada modo de los efectos pedidos, al tamaño pedido, sobre un fondo de escritorio oscuro.</summary>
    public static void RunSome(string folder, string[] ids, double w, double h)
    {
        Directory.CreateDirectory(folder);
        var art = FakeArt();
        foreach (var entry in EffectCatalog.All)
        {
            if (Array.IndexOf(ids, entry.Id) < 0) continue;
            int modes = entry.Create().Modes.Length;
            for (int m = 0; m < modes; m++)
            {
                var ctx = new VisualContext
                {
                    Audio = new AudioFrame(),
                    Media = new MediaSnapshot("It Feels Like I've Forgotten Something", "reidenshi", null, true),
                    Art = art, PixelsPerDip = 1, Width = w, Height = h,
                };
                ctx.Palette = Palette.FromArt(art);
                var effect = entry.Create();
                effect.Mode = m;
                for (int f = 0; f < 150; f++)
                {
                    ctx.Dt = 1 / 60.0;
                    ctx.Time += ctx.Dt;
                    Simulate(ctx.Audio, ctx.Time, f);
                    effect.Update(ctx);
                }
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x05, 0x05, 0x0C), Color.FromRgb(0x16, 0x10, 0x2A), 90), null, new Rect(0, 0, w, h));
                    effect.Render(dc, ctx);
                }
                var rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(Path.Combine(folder, $"{entry.Id}_{m}.png"));
                enc.Save(fs);
            }
        }
    }

    /// <summary>Audio inventado: bajo que golpea cada 0,5 s, medios y agudos ondulando.</summary>
    public static void Simulate(AudioFrame a, double t, int frame)
    {
        double beatPhase = t % 0.5;
        a.Beat = frame % 30 == 0;
        a.BeatPulse = Math.Exp(-beatPhase * 6);
        a.Bass = 0.45 + 0.45 * a.BeatPulse;
        a.Mid = 0.5 + 0.2 * Math.Sin(t * 3);
        a.Treble = 0.35 + 0.2 * Math.Sin(t * 7);
        a.Volume = 0.6 + 0.2 * a.BeatPulse;
        a.LevelL = 0.12 + 0.08 * a.BeatPulse;
        a.LevelR = 0.10 + 0.06 * Math.Sin(t * 5) + 0.06;
        a.HasSignal = true;
        for (int i = 0; i < AudioFrame.FineCount; i++)
        {
            double u = (double)i / AudioFrame.FineCount;
            a.Fine[i] = Math.Clamp(0.75 - u * 0.4 + 0.18 * Math.Sin(u * 19 + t * 4) + (u < 0.25 ? a.BeatPulse * 0.3 : 0), 0, 1);
        }
        for (int i = 0; i < AudioFrame.BarCount; i++)
        {
            a.Bars[i] = a.Fine[i * AudioFrame.FineCount / AudioFrame.BarCount];
            a.Peaks[i] = Math.Min(1, a.Bars[i] + 0.08);
        }
        for (int i = 0; i < AudioFrame.WaveSize; i++)
            a.Wave[i] = (float)(0.5 * Math.Sin(i * 0.035 + t * 20) + 0.2 * Math.Sin(i * 0.19));
    }

    private static BitmapSource FakeArt()
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xE8, 0x4A, 0x27), Color.FromRgb(0x1E, 0x3A, 0x8A), 45), null, new Rect(0, 0, 256, 256));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xF5, 0xC5, 0x18)), null, new Point(128, 120), 60, 60);
        }
        var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private sealed class EdgeGlowPreview
    {
        private readonly VisualContext _c;
        public EdgeGlowPreview(VisualContext c) => _c = c;

        public void Draw(DrawingContext dc)
        {
            var v = new EdgeGlowView { Context = _c };
            v.Measure(new Size(_c.Width, _c.Height));
            v.Arrange(new Rect(0, 0, _c.Width, _c.Height));
            v.UpdateLayout();
            var brush = new VisualBrush(v);
            dc.DrawRectangle(brush, null, new Rect(0, 0, _c.Width, _c.Height));
        }
    }
}
