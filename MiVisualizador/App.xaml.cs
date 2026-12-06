using System;
using System.Threading;
using System.Windows;

namespace MiVisualizador;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private const string OpenPanelSignal = "MiVisualizador.AbrirPanel";
    private AudioCapture? _audio;
    private MediaInfoService? _media;
    private TrayIcon? _tray;
    private Controller? _controller;
    private bool _quitting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Modos de prueba: dibujan a PNG y salen sin tocar el escritorio.
        if (e.Args.Length == 2 && (e.Args[0] == "--snapshots" || e.Args[0] == "--panelshots"))
        {
            try
            {
                if (e.Args[0] == "--snapshots") Snapshots.Run(e.Args[1]);
                else PanelShots.Run(e.Args[1]);
            }
            catch (Exception ex)
            {
                System.IO.Directory.CreateDirectory(e.Args[1]);
                System.IO.File.WriteAllText(System.IO.Path.Combine(e.Args[1], "error.txt"), ex.ToString());
            }
            Shutdown();
            return;
        }

        // "--fxshots carpeta id1,id2 ancho alto": cada modo de esos efectos a PNG sobre fondo oscuro.
        if (e.Args.Length == 5 && e.Args[0] == "--fxshots")
        {
            try { Snapshots.RunSome(e.Args[1], e.Args[2].Split(','), double.Parse(e.Args[3]), double.Parse(e.Args[4])); }
            catch (Exception ex)
            {
                System.IO.Directory.CreateDirectory(e.Args[1]);
                System.IO.File.WriteAllText(System.IO.Path.Combine(e.Args[1], "error.txt"), ex.ToString());
            }
            Shutdown();
            return;
        }

        // "--envshots carpeta ancho alto": cada mundo de Entornos a PNG.
        if (e.Args.Length == 4 && e.Args[0] == "--envshots")
        {
            try { Snapshots.RunEnv(e.Args[1], double.Parse(e.Args[2]), double.Parse(e.Args[3])); }
            catch (Exception ex)
            {
                System.IO.Directory.CreateDirectory(e.Args[1]);
                System.IO.File.WriteAllText(System.IO.Path.Combine(e.Args[1], "error.txt"), ex.ToString());
            }
            Shutdown();
            return;
        }

        // Prueba: abre los widgets encendidos unos segundos, guarda una captura de la pantalla y sale.
        // No usa el candado de una sola instancia, no guarda ajustes ni registra atajos.
        if (e.Args.Length == 2 && e.Args[0] == "--trywidgets")
        {
            var trySettings = AppSettings.Load();
            var a = new AudioCapture();
            a.Start();
            var m = new MediaInfoService();
            _ = m.StartAsync();
            var ctl = new Controller(trySettings, a, m);
            ctl.SyncWidgets();
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try
                {
                    var b = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
                    using var bmp = new System.Drawing.Bitmap(b.Width, b.Height);
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                        g.CopyFromScreen(b.Location, System.Drawing.Point.Empty, b.Size);
                    bmp.Save(e.Args[1]);
                }
                catch (Exception ex)
                {
                    System.IO.File.WriteAllText(e.Args[1] + ".error.txt", ex.ToString());
                }
                ctl.CloseWidgetsForTest();
                a.Dispose();
                m.Dispose();
                Shutdown();
            };
            timer.Start();
            return;
        }

        _singleInstance = new Mutex(true, "MiVisualizador.UnaSolaInstancia", out bool isFirst);
        if (!isFirst)
        {
            // Ya está abierta (p. ej. se pulsó el icono de la barra de tareas otra vez): que abra su panel.
            _singleInstance = null;
            try
            {
                if (EventWaitHandle.TryOpenExisting(OpenPanelSignal, out var signal))
                    using (signal) signal.Set();
            }
            catch { }
            Shutdown();
            return;
        }
        var openPanel = new EventWaitHandle(false, EventResetMode.AutoReset, OpenPanelSignal);
        var listener = new Thread(() =>
        {
            while (openPanel.WaitOne())
            {
                if (_quitting) break;
                Dispatcher.BeginInvoke(() => _controller?.OpenPanel());
            }
        }) { IsBackground = true, Name = "AbrirPanel" };
        listener.Start();

        DispatcherUnhandledException += (_, args) => args.Handled = true; // no caerse por un fallo puntual

        var settings = AppSettings.Load();
        _audio = new AudioCapture();
        _audio.Start();
        _media = new MediaInfoService();

        _controller = new Controller(settings, _audio, _media);
        _controller.QuitRequested += Quit;
        _tray = new TrayIcon();
        _controller.Start(_tray);
        _ = _media.StartAsync();

        if (e.Args.Length > 0 && e.Args[0] == "--panel") _controller.OpenPanel();
    }

    private void Quit()
    {
        if (_quitting) return;
        _quitting = true;
        _tray?.Dispose();
        _media?.Dispose();
        _audio?.Dispose();
        _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (!_quitting && _singleInstance != null)
        {
            _quitting = true;
            _tray?.Dispose();
            _media?.Dispose();
            _audio?.Dispose();
        }
        base.OnExit(e);
    }
}
