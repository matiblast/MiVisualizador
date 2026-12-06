using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>
/// Dirige la app: crea y cierra las ventanas de los widgets según los ajustes, abre el panel y la
/// pantalla completa, aplica perfiles y guarda. El panel habla siempre con esta clase.
/// </summary>
internal sealed class Controller
{
    public AppSettings Settings { get; }
    public VisualEngine Engine { get; }

    private readonly Dictionary<string, WidgetWindow> _windows = new();
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _profileTimer;
    private readonly DispatcherTimer _zTimer;
    private TrayIcon? _tray;
    private Hotkeys? _hotkeys;
    private PanelWindow? _panel;
    private FullscreenWindow? _fullscreen;
    private bool _quitting;
    private string _lastTimeApplied = "";
    private string? _appProfile;       // perfil activado por un programa abierto
    private string? _beforeAppProfile; // perfil que había antes, para volver

    /// <summary>Algo cambió desde fuera del panel (perfil, atajo, pantalla completa).</summary>
    public event Action? Changed;
    /// <summary>Todos los widgets que se pueden mover están bloqueados.</summary>
    public bool AllLocked => Settings.Widgets.Where(w => w.On).All(w => w.Locked);
    public bool IsFullscreenOpen => _fullscreen != null;

    public Controller(AppSettings settings, AudioCapture audio, MediaInfoService media)
    {
        Settings = settings;
        EnvironmentWidget.Config = () => Settings.Env ??= new EnvConfig();
        Settings.Env ??= new EnvConfig();
        if (!Settings.Env.Migrated)
        {
            Settings.Widget("environments").Mode = 0;
            Settings.Env.Migrated = true;
        }
        Engine = new VisualEngine(settings, audio, media);
        AlbumBackdropWidget.Tiny = () => Engine.ArtTiny;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); Settings.Save(); };
        _profileTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _profileTimer.Tick += (_, _) => CheckAutoProfiles();
        _zTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _zTimer.Tick += (_, _) => KeepOnTopOfOtherWallpapers();
    }

    public void Start(TrayIcon tray)
    {
        _tray = tray;
        tray.OpenPanelRequested += OpenPanel;
        tray.FullscreenRequested += ToggleFullscreen;
        tray.ToggleVisibleRequested += ToggleVisible;
        tray.LockRequested += SetLockAll;
        tray.ProfileRequested += name => ApplyProfile(name);
        tray.ExitRequested += Quit;
        tray.SetVisibleState(Settings.Visible);
        tray.SetLockState(AllLocked);
        RefreshTrayProfiles();

        _hotkeys = new Hotkeys();
        _hotkeys.Add('F', ToggleFullscreen);
        _hotkeys.Add('M', ToggleVisible);

        Settings.System.StartWithWindows = StartupLauncher.IsEnabled();
        try { ListeningTracker.EnsureStarted(); } catch { }
        SyncWidgets();
        _profileTimer.Start();
        _zTimer.Start();
    }

    /// <summary>
    /// Los widgets "en el escritorio" son ventanas al fondo del todo. Si algo se mete entre ellos y el
    /// escritorio, o cambió su orden, se vuelven a apilar: el de más atrás pegado al escritorio.
    /// </summary>
    private List<WidgetWindow> BackToFront() =>
        Settings.Widgets.Where(w => w.On).OrderBy(w => w.Order)
            .Select(c => _windows.TryGetValue(c.Id, out var w) ? w : null).Where(w => w != null).Select(w => w!)
            .OrderBy(w => w.IsFull ? 0 : 1).ToList();

    private void KeepOnTopOfOtherWallpapers()
    {
        if (_windows.Values.Any(w => w.IsBusy)) return; // no tocar nada mientras se arrastra
        var order = BackToFront().Where(w => w.OnDesktop).ToList();
        if (order.Count == 0) return;
        IntPtr progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return;
        bool ok = true;
        IntPtr h = progman;
        foreach (var w in order)
        {
            h = Native.GetWindow(h, Native.GW_HWNDPREV);
            if (h != w.Handle) { ok = false; break; }
        }
        if (ok) return;
        StackDesktopWidgets(order);
    }

    private static void StackDesktopWidgets(List<WidgetWindow> backToFront)
    {
        // Del frente hacia atrás: cada uno se coloca pegado al escritorio, debajo del anterior.
        for (int i = backToFront.Count - 1; i >= 0; i--) backToFront[i].PushToBottom(force: true);
    }

    /// <summary>Programas de fondo animado abiertos que pueden taparnos o encimarse.</summary>
    public static List<string> OtherWallpaperApps()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["weyv"] = "Weyv",
            ["lively"] = "Lively Wallpaper",
            ["livelywpf"] = "Lively Wallpaper",
            ["wallpaper32"] = "Wallpaper Engine",
            ["wallpaper64"] = "Wallpaper Engine",
            ["rainmeter"] = "Rainmeter",
        };
        var found = new List<string>();
        try
        {
            foreach (var p in Process.GetProcesses())
                if (names.TryGetValue(p.ProcessName, out var n) && !found.Contains(n)) found.Add(n);
        }
        catch { }
        return found;
    }

    // ------------------------------------------------------------------
    //  Widgets en el escritorio
    // ------------------------------------------------------------------

    public DesktopWidget? CreateWidget(string id) => WidgetRegistry.Find(id)?.Create();

    /// <summary>Abre las ventanas de los widgets encendidos, cierra las demás y respeta el orden.</summary>
    public void SyncWidgets()
    {
        if (_quitting) return;
        var wanted = Settings.Visible
            ? Settings.Widgets.Where(w => w.On && WidgetRegistry.Find(w.Id) != null).OrderBy(w => w.Order).ToList()
            : new List<WidgetConfig>();

        foreach (var id in _windows.Keys.ToList())
        {
            if (wanted.Any(w => w.Id == id)) continue;
            _windows[id].CloseByUs(fade: true);
            _windows.Remove(id);
        }

        foreach (var cfg in wanted)
        {
            if (_windows.TryGetValue(cfg.Id, out var win))
            {
                win.ApplyLook();
                continue;
            }
            var widget = CreateWidget(cfg.Id);
            if (widget == null) continue;
            win = new WidgetWindow(Engine, cfg, widget);
            win.Lost += OnWindowLost;
            win.Moved += _ => { Save(); Changed?.Invoke(); };
            win.OpenRequested += w => OpenPanel(w.WidgetId);
            _windows[cfg.Id] = win;
            win.Start();
        }
        RestackWidgets();
    }

    /// <summary>Reordena: los de abajo en la lista se colocan primero (quedan detrás).</summary>
    public void RestackWidgets()
    {
        var order = BackToFront();
        foreach (var win in order.Where(w => !w.OnDesktop)) win.Reposition();
        StackDesktopWidgets(order.Where(w => w.OnDesktop).ToList());
    }

    private void OnWindowLost(WidgetWindow w)
    {
        // Explorer se reinició y se llevó la ventana: se vuelve a crear.
        if (_quitting) return;
        _windows.Remove(w.WidgetId);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        t.Tick += (_, _) => { t.Stop(); SyncWidgets(); };
        t.Start();
    }

    public void SetWidgetOn(string id, bool on)
    {
        var cfg = Settings.Widget(id);
        if (on && !cfg.On) cfg.Order = Settings.Widgets.Max(w => w.Order) + 1; // entra al frente
        cfg.On = on;
        SyncWidgets();
        Save();
    }

    public void ApplyWidget(string id)
    {
        if (_windows.TryGetValue(id, out var win))
        {
            win.ApplyLook();
            win.ApplyRect();
        }
        Save();
    }

    public void MoveWidget(string id, int delta)
    {
        var list = Settings.Widgets.Where(w => w.On).OrderBy(w => w.Order).ToList();
        int i = list.FindIndex(w => w.Id == id);
        int j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        for (int k = 0; k < list.Count; k++) list[k].Order = k;
        RestackWidgets();
        Save();
    }

    public void ResetWidgetPosition(string id)
    {
        var cfg = Settings.Widget(id);
        cfg.Width = cfg.Height = 0;
        cfg.X = cfg.Y = 0;
        if (_windows.TryGetValue(id, out var win))
        {
            win.CloseByUs();
            _windows.Remove(id);
        }
        SyncWidgets();
        Save();
    }

    public void ToggleVisible()
    {
        Settings.Visible = !Settings.Visible;
        _tray?.SetVisibleState(Settings.Visible);
        SyncWidgets();
        Save();
        Changed?.Invoke();
    }

    /// <summary>Bloquea o desbloquea todos los widgets a la vez.</summary>
    public void SetLockAll(bool locked)
    {
        foreach (var cfg in Settings.Widgets.Where(w => w.On)) cfg.Locked = locked;
        foreach (var w in _windows.Values) w.ApplyLook();
        _tray?.SetLockState(locked);
        Save();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------
    //  Aspecto, audio y guardado
    // ------------------------------------------------------------------

    public void RefreshLook()
    {
        Engine.RefreshPalette();
        Save();
    }

    public void ApplyAudio()
    {
        Engine.ApplyAudioSettings();
        Save();
    }

    public void Save()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ------------------------------------------------------------------
    //  Panel y pantalla completa
    // ------------------------------------------------------------------

    public void OpenPanel() => OpenPanel(null);

    /// <summary>Abre el panel; con un id, directamente en los ajustes de ese widget.</summary>
    public void OpenPanel(string? widgetId)
    {
        if (_panel == null)
        {
            _panel = new PanelWindow(this);
            _panel.Closed += (_, _) => _panel = null;
            _panel.Show();
        }
        if (_panel.WindowState == WindowState.Minimized) _panel.WindowState = WindowState.Normal;
        if (widgetId != null) _panel.OpenWidget(widgetId);
        _panel.Activate();
    }

    public void ToggleFullscreen()
    {
        if (_fullscreen != null)
        {
            _fullscreen.Close();
            return;
        }
        _fullscreen = new FullscreenWindow(Engine, () => { Save(); Changed?.Invoke(); }, CreateWidget);
        _fullscreen.Closed += (_, _) => { _fullscreen = null; Changed?.Invoke(); };
        _fullscreen.ShowOnMonitor();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------
    //  Perfiles
    // ------------------------------------------------------------------

    public void SaveProfile(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        var p = Settings.ToProfile(name);
        int i = Settings.Profiles.FindIndex(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (i >= 0)
        {
            p.AutoApp = Settings.Profiles[i].AutoApp;
            p.AutoTime = Settings.Profiles[i].AutoTime;
            Settings.Profiles[i] = p;
        }
        else
        {
            Settings.Profiles.Add(p);
        }
        Settings.ActiveProfile = name;
        RefreshTrayProfiles();
        Save();
    }

    public bool ApplyProfile(string name)
    {
        var p = Settings.Profiles.FirstOrDefault(x => x.Name == name);
        if (p == null) return false;
        Settings.ApplyProfile(p);
        foreach (var w in _windows.Values.ToList()) w.CloseByUs();
        _windows.Clear();
        Engine.ApplyAudioSettings();
        Engine.RefreshPalette();
        SyncWidgets();
        RefreshTrayProfiles();
        Save();
        Changed?.Invoke();
        return true;
    }

    public void DeleteProfile(string name)
    {
        Settings.Profiles.RemoveAll(p => p.Name == name);
        if (Settings.ActiveProfile == name) Settings.ActiveProfile = "";
        RefreshTrayProfiles();
        Save();
    }

    public void RefreshTrayProfiles() =>
        _tray?.SetProfiles(Settings.Profiles.Select(p => p.Name).ToList(), Settings.ActiveProfile);

    private void CheckAutoProfiles()
    {
        if (!Settings.System.AutoProfiles || Settings.Profiles.Count == 0) return;

        // A una hora.
        string now = DateTime.Now.ToString("HH:mm");
        if (now != _lastTimeApplied)
        {
            var timed = Settings.Profiles.FirstOrDefault(p => p.AutoTime.Trim() == now);
            if (timed != null)
            {
                _lastTimeApplied = now;
                if (Settings.ActiveProfile != timed.Name) ApplyProfile(timed.Name);
            }
        }

        // Mientras un programa está abierto.
        var withApp = Settings.Profiles.Where(p => p.AutoApp.Trim().Length > 0).ToList();
        if (withApp.Count == 0) return;
        HashSet<string> running;
        try
        {
            running = new HashSet<string>(Process.GetProcesses().Select(p => p.ProcessName.ToLowerInvariant()));
        }
        catch
        {
            return;
        }
        var match = withApp.FirstOrDefault(p => running.Contains(Exe(p.AutoApp)));
        if (match != null && _appProfile != match.Name)
        {
            _beforeAppProfile ??= Settings.ActiveProfile;
            _appProfile = match.Name;
            ApplyProfile(match.Name);
        }
        else if (match == null && _appProfile != null)
        {
            string? back = _beforeAppProfile;
            _appProfile = null;
            _beforeAppProfile = null;
            if (!string.IsNullOrEmpty(back)) ApplyProfile(back);
        }
    }

    private static string Exe(string s)
    {
        s = s.Trim().ToLowerInvariant();
        return s.EndsWith(".exe") ? s[..^4] : s;
    }

    // ------------------------------------------------------------------
    //  Salir
    // ------------------------------------------------------------------

    public event Action? QuitRequested;

    /// <summary>Solo para la prueba --trywidgets: cierra las ventanas sin guardar nada.</summary>
    public void CloseWidgetsForTest()
    {
        _quitting = true;
        foreach (var w in _windows.Values.ToList())
        {
            try { w.CloseByUs(); } catch { }
        }
        _windows.Clear();
    }

    public void Quit()
    {
        if (_quitting) return;
        _quitting = true;
        _profileTimer.Stop();
        _zTimer.Stop();
        try { _fullscreen?.Close(); } catch { }
        try { _panel?.Close(); } catch { }
        foreach (var w in _windows.Values.ToList())
        {
            try { w.CloseByUs(); } catch { }
        }
        _windows.Clear();
        _hotkeys?.Dispose();
        _saveTimer.Stop();
        Settings.Save();
        QuitRequested?.Invoke();
    }
}
