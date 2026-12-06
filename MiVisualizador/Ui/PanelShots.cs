using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MiVisualizador;

/// <summary>
/// Modo de prueba: "MiVisualizador.dll --panelshots carpeta" abre el panel fuera de la pantalla,
/// con audio simulado, y guarda un PNG por página. No guarda ajustes ni toca el escritorio.
/// </summary>
internal static class PanelShots
{
    public static void Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var settings = AppSettings.Load();
        settings.Widget("orb").On = true;
        settings.Widget("environments").On = false;
        var audio = new AudioCapture();
        var media = new MediaInfoService();
        var app = new Controller(settings, audio, media);
        var panel = new PanelWindow(app) { Left = -12000, Top = 0, ShowActivated = false, ForceDrawAll = true };
        panel.Show();

        double t = 0;
        void Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                t += 1 / 30.0;
                Snapshots.Simulate(app.Engine.Analyzer.Frame, t, i);
                app.Engine.ManualFrame(1 / 30.0);
                Pump();
            }
        }

        foreach (var id in new[] { "widgets", "audio", "fullscreen", "profiles", "system" })
        {
            panel.Show(id);
            Frames(40);
            Save(panel, Path.Combine(folder, id + ".png"));
            SaveFullPage(panel, Path.Combine(folder, id + "_full.png"));
        }
        panel.OpenDetailForShots("orb");
        Frames(40);
        Save(panel, Path.Combine(folder, "detail_orb.png"));
        SaveFullPage(panel, Path.Combine(folder, "detail_orb_full.png"));
        panel.OpenDetailForShots("nowplaying");
        Frames(40);
        SaveFullPage(panel, Path.Combine(folder, "detail_nowplaying_full.png"));
        panel.OpenDetailForShots("environments");
        Frames(90);
        SaveFullPage(panel, Path.Combine(folder, "detail_env_full.png"));
        panel.Close();
        DesktopShot(app, Path.Combine(folder, "desktop.png"));
        CoverShot(app, "terrain", 2, Path.Combine(folder, "terrain_cover.png"));
        CoverShot(app, "starfield", 0, Path.Combine(folder, "starfield_cover.png"));
    }

    /// <summary>Un visualizador con "Cubrir toda la pantalla", a 1920x1080.</summary>
    private static void CoverShot(Controller app, string id, int mode, string path)
    {
        if (app.CreateWidget(id) is not EffectWidget w) return;
        w.Mode = mode;
        w.Cover = true;
        var ctx = new Effects.VisualContext { PixelsPerDip = 1, Width = 1920, Height = 1080 };
        double t = 0;
        for (int f = 0; f < 90; f++)
        {
            t += 1 / 30.0;
            Snapshots.Simulate(app.Engine.Analyzer.Frame, t, f);
            app.Engine.Fill(ctx);
            ctx.Dt = 1 / 30.0; ctx.Time = t; ctx.Width = 1920; ctx.Height = 1080;
            w.Update(ctx);
        }
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Magenta, null, new Rect(0, 0, 1920, 1080)); // si se ve magenta, no cubre
            w.Render(dc, ctx, new Rect(0, 0, 1920, 1080));
        }
        Write(dv, 1920, 1080, path);
    }

    /// <summary>El escritorio de referencia: Entornos, neón, CD, reproductor, calendario y stats.</summary>
    private static void DesktopShot(Controller app, string path)
    {
        const double W = 1920, H = 1080;
        var spots = new (string Id, int Mode, Rect R)[]
        {
            ("environments", 0, new Rect(0, 0, W, H)),
            ("neon", 0, new Rect((W - 1300) / 2, 50, 1300, 240)),
            ("cd", 0, new Rect(80 - 280, 870 - 280, 560, 560)),
            ("nowplaying", 0, new Rect((W - 680) / 2, 900, 680, 150)),
            ("calendar", 0, new Rect(W - 300 - 30, H - 270 - 20, 300, 270)),
            ("stats", 0, new Rect(W - 560 - 10, 8, 560, 40)),
        };
        var ctx = new Effects.VisualContext { PixelsPerDip = 1 };
        var widgets = new System.Collections.Generic.List<(Widgets.DesktopWidget W, Rect R)>();
        foreach (var (id, mode, r) in spots)
        {
            var w = app.CreateWidget(id);
            if (w == null) continue;
            w.Mode = mode;
            widgets.Add((w, r));
        }
        var media = new MediaSnapshot("It Feels Like I've Forgotten Something", "reidenshi", null, true);
        double t = 0;
        for (int f = 0; f < 90; f++)
        {
            t += 1 / 30.0;
            Snapshots.Simulate(app.Engine.Analyzer.Frame, t, f);
            app.Engine.Fill(ctx);
            ctx.Media = media;
            ctx.Dt = 1 / 30.0;
            ctx.Time = t;
            foreach (var (w, r) in widgets)
            {
                ctx.Width = r.Width;
                ctx.Height = r.Height;
                try { w.Update(ctx); } catch { }
            }
        }
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, W, H));
            foreach (var (w, r) in widgets)
            {
                ctx.Width = r.Width;
                ctx.Height = r.Height;
                dc.PushTransform(new TranslateTransform(r.X, r.Y));
                try { w.Render(dc, ctx, new Rect(0, 0, r.Width, r.Height)); } catch { }
                dc.Pop();
            }
        }
        Write(dv, (int)W, (int)H, path);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static void Save(Window w, string path)
    {
        var root = (FrameworkElement)w.Content;
        Write(root, (int)root.ActualWidth, (int)root.ActualHeight, path);
    }

    private static void SaveFullPage(PanelWindow w, string path)
    {
        var page = w.CurrentPage;
        if (page == null) return;
        double width = page.ActualWidth + page.Margin.Left + page.Margin.Right;
        double height = page.ActualHeight + page.Margin.Top + page.Margin.Bottom;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)Application.Current.FindResource("B.Bg"), null, new Rect(0, 0, width, height));
            dc.DrawRectangle(new VisualBrush(page)
                {
                    Stretch = Stretch.Fill,
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, 0, page.ActualWidth, page.ActualHeight),
                },
                null, new Rect(page.Margin.Left, page.Margin.Top, page.ActualWidth, page.ActualHeight));
        }
        WriteVisual(dv, (int)width, (int)height, path);
    }

    private static void Write(Visual v, int w, int h, string path)
    {
        var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
        rtb.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    private static void WriteVisual(DrawingVisual v, int w, int h, string path) => Write(v, w, h, path);
}
