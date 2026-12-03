using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>
/// Una ventana transparente por widget activo. "En el escritorio" queda pegada al fondo, justo encima
/// del escritorio y detrás de todas las ventanas (en Windows 11 24H2/25H2 las hijas de Progman no se ven).
/// Como en Weyv: al pasar el ratón se resalta, se arrastra desde cualquier parte y se cambia el tamaño
/// desde la esquina. Bloqueado no se mueve y deja pasar los clics. Doble clic abre sus ajustes.
/// </summary>
internal sealed class WidgetWindow : Window
{
    private const long WS_EX_TRANSPARENT = 0x20;
    private static readonly Brush HitBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0)));

    private readonly VisualEngine _engine;
    private readonly WidgetConfig _cfg;
    private readonly WidgetView _view;
    private readonly Grid _root;
    private readonly Border _hover;
    private readonly Border _label;
    private readonly Thumb _grip;
    private readonly DispatcherTimer _timer;
    private IntPtr _hwnd;
    private bool _closingByUs;
    private bool _zByUs;
    private bool _armed;
    private bool _busy; // arrastrando o cambiando el tamaño
    private Point _down;

    public DesktopWidget Widget { get; }
    public string WidgetId => _cfg.Id;
    public bool IsScreenWidget => Widget.Group == "Pantalla completa";
    /// <summary>Ocupa el monitor entero (pantalla completa o "Cubrir toda la pantalla").</summary>
    public bool IsFull => IsScreenWidget || (_cfg.Cover && Widget is EffectWidget);
    public IntPtr Handle => _hwnd;
    public bool OnDesktop => _cfg.Placement == "desktop";

    /// <summary>Se movió o cambió de tamaño con el ratón: hay que guardar.</summary>
    public event Action<WidgetWindow>? Moved;
    /// <summary>Doble clic: abrir los ajustes de este widget.</summary>
    public event Action<WidgetWindow>? OpenRequested;
    /// <summary>La ventana se cerró sin que la cerráramos nosotros.</summary>
    public event Action<WidgetWindow>? Lost;

    public WidgetWindow(VisualEngine engine, WidgetConfig cfg, DesktopWidget widget)
    {
        _engine = engine;
        _cfg = cfg;
        Widget = widget;

        Title = "MiVisualizador · " + widget.Name;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -30000;
        Top = -30000;

        _view = new WidgetView(engine, widget);

        // Resaltado al pasar el ratón: borde fino, fondo apenas visible y el nombre arriba.
        _hover = new Border
        {
            Opacity = 0,
            IsHitTestVisible = false,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.FromArgb(0x22, 0x10, 0x10, 0x18)),
        };
        _label = new Border
        {
            Opacity = 0,
            IsHitTestVisible = false,
            Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x16, 0x16, 0x1B)),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 3, 9, 4),
            Margin = new Thickness(8),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = widget.Name, Foreground = Brushes.White, FontSize = 11.5, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI") },
        };

        _grip = new Thumb
        {
            Opacity = 0,
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 3, 3),
            Cursor = Cursors.SizeNWSE,
            Template = GripTemplate(),
        };

        _root = new Grid();
        _root.Children.Add(_view);
        _root.Children.Add(_hover);
        _root.Children.Add(_label);
        _root.Children.Add(_grip);
        Content = _root;

        MouseEnter += (_, _) => { if (CanGrab) ShowHover(true); };
        MouseLeave += (_, _) => { if (!_busy) ShowHover(false); };
        PreviewMouseLeftButtonDown += OnDown;
        PreviewMouseMove += OnMove;
        PreviewMouseLeftButtonUp += OnUp;
        LostMouseCapture += (_, _) => EndGesture();
        MouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.Left) OpenRequested?.Invoke(this);
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _timer.Tick += (_, _) => Tick();
        Closed += (_, _) =>
        {
            _timer.Stop();
            _view.Detach();
            if (!_closingByUs) Lost?.Invoke(this);
        };
    }

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    private static ControlTemplate GripTemplate()
    {
        // Tres puntos en diagonal, discretos, como una esquina para agarrar.
        var t = new ControlTemplate(typeof(Thumb));
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var path = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        path.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 15,5 L 5,15 M 15,10 L 10,15 M 15,14.5 L 14.5,15"));
        path.SetValue(System.Windows.Shapes.Shape.StrokeProperty, new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
        path.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty, 1.6);
        path.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        path.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        grid.AppendChild(path);
        t.VisualTree = grid;
        return t;
    }

    /// <summary>Se puede agarrar con el ratón: no está bloqueado ni ocupa la pantalla entera.</summary>
    private bool CanGrab => !_cfg.Locked && !IsFull;

    // ------------------------------------------------------------------
    //  Arranque, ajustes y colocación
    // ------------------------------------------------------------------

    public void Start()
    {
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_hwnd)?.AddHook(ZHook);
        EnsureRect();
        ApplyLook();
        // Aparece con un fundido y un leve acercamiento, en vez de saltar de golpe.
        _root.Opacity = 0;
        _root.RenderTransformOrigin = new Point(0.5, 0.5);
        var zoom = new ScaleTransform(IsFull ? 1 : 0.94, IsFull ? 1 : 0.94);
        _root.RenderTransform = zoom;
        Show();
        Place();
        _timer.Start();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var d = new Duration(TimeSpan.FromMilliseconds(IsFull ? 650 : 380));
        _root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, d) { EasingFunction = ease });
        if (!IsFull)
        {
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1, d) { EasingFunction = ease });
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, 1, d) { EasingFunction = ease });
        }
    }

    /// <summary>Modo, opacidad, cubrir pantalla, bloqueo y si deja pasar los clics.</summary>
    public void ApplyLook()
    {
        Widget.Mode = Math.Clamp(_cfg.Mode, 0, Widget.Modes.Length - 1);
        if (Widget is EffectWidget ew) ew.Cover = _cfg.Cover;
        _view.Opacity = Math.Clamp(_cfg.Opacity, 0.1, 1);
        // Un fondo casi invisible hace que todo el rectángulo se pueda agarrar.
        _root.Background = CanGrab ? HitBrush : Brushes.Transparent;
        if (!CanGrab) ShowHover(false);
        _view.InvalidateVisual();
        if (_hwnd != IntPtr.Zero) ApplyExStyle();
    }

    /// <summary>Rectángulo en pantalla: el guardado, o el monitor entero si ocupa la pantalla completa.</summary>
    private System.Drawing.Rectangle TargetRect()
    {
        if (!IsFull) return new System.Drawing.Rectangle(_cfg.X, _cfg.Y, _cfg.Width, _cfg.Height);
        return ScreenFor().Bounds;
    }

    private System.Windows.Forms.Screen ScreenFor()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        foreach (var s in screens)
            if (s.Bounds.Contains(_cfg.X + _cfg.Width / 2, _cfg.Y + _cfg.Height / 2)) return s;
        return System.Windows.Forms.Screen.PrimaryScreen ?? screens[0];
    }

    /// <summary>Tamaño y posición por defecto la primera vez.</summary>
    private void EnsureRect()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var screen = ScreenFor();
        if (IsScreenWidget)
        {
            var b = screen.Bounds;
            _cfg.X = b.X; _cfg.Y = b.Y; _cfg.Width = b.Width; _cfg.Height = b.Height;
            return;
        }

        bool visible = _cfg.Width >= 60 && _cfg.Height >= 40 &&
                       Array.Exists(screens, s => s.Bounds.IntersectsWith(new System.Drawing.Rectangle(_cfg.X, _cfg.Y, _cfg.Width, _cfg.Height)));
        if (visible) return;

        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var area = screen.WorkingArea;
        var size = Widget.DefaultSize;
        _cfg.Width = (int)Math.Min(area.Width * 0.9, size.Width * scale);
        _cfg.Height = (int)Math.Min(area.Height * 0.9, size.Height * scale);
        (double fx, double fy) = DefaultSpot(_cfg.Id);
        _cfg.X = area.X + (int)((area.Width - _cfg.Width) * fx);
        _cfg.Y = area.Y + (int)((area.Height - _cfg.Height) * fy);
        if (_cfg.Id == "cd" && _cfg.Mode == 0)
        {
            // El CD va en la esquina de abajo a la izquierda, cortado por el borde de la pantalla.
            var sb = screen.Bounds;
            _cfg.X = sb.X;
            _cfg.Y = sb.Y + (int)(sb.Height * 0.611);
        }
    }

    private static (double, double) DefaultSpot(string id) => id switch
    {
        "nowplaying" => (0.5, 0.97),
        "nowtext" => (0.04, 0.96),
        "calendar" => (0.98, 0.96),
        "stats" => (0.99, 0.02),
        "clock" => (0.97, 0.06),
        "neon" => (0.5, 0.05),
        "lyrics" => (0.5, 0.3),
        "disk" => (0.98, 0.5),
        "liststats" => (0.02, 0.4),
        "cd" or "vinyl" or "cassette" => (0.02, 0.9),
        "bars" or "waterfall" or "scope" or "terrain" or "hex" => (0.5, 0.78),
        _ => (0.5, 0.45),
    };

    private void Place()
    {
        Widget.Mode = Math.Clamp(_cfg.Mode, 0, Widget.Modes.Length - 1);
        var r = TargetRect();
        _zByUs = true;
        switch (_cfg.Placement)
        {
            case "top":
                Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                break;
            case "normal":
                Native.SetWindowPos(_hwnd, Native.HWND_NOTOPMOST, r.X, r.Y, r.Width, r.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                break;
            default:
                Native.SetWindowPos(_hwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                Native.SetWindowPos(_hwnd, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
                break;
        }
        _zByUs = false;
        if (OnDesktop) PushToBottom(force: true);
        ApplyExStyle();
    }

    /// <summary>Vuelve a colocar la ventana (cambió la ubicación, el tamaño o el orden).</summary>
    public void Reposition() => Place();
    public void ApplyRect() { if (_hwnd != IntPtr.Zero) Place(); }

    /// <summary>Lleva la ventana al fondo: justo encima de Progman, por debajo de cualquier otra ventana.</summary>
    public void PushToBottom(bool force = false)
    {
        if (!OnDesktop || _hwnd == IntPtr.Zero) return;
        IntPtr progman = Native.FindWindow("Progman", null);
        IntPtr after = progman != IntPtr.Zero ? Native.GetWindow(progman, Native.GW_HWNDPREV) : IntPtr.Zero;
        if (after == _hwnd)
        {
            if (!force) return; // ya está justo encima del escritorio
            after = Native.GetWindow(_hwnd, Native.GW_HWNDPREV);
        }
        if (after == IntPtr.Zero) after = Native.HWND_BOTTOM;
        _zByUs = true;
        Native.SetWindowPos(_hwnd, after, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        _zByUs = false;
    }

    /// <summary>Si otra app intenta subir la ventana (un clic, otra ventana activa), se queda al fondo.</summary>
    private IntPtr ZHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_WINDOWPOSCHANGING = 0x0046;
        if (msg == WM_WINDOWPOSCHANGING && OnDesktop && !_zByUs)
        {
            var pos = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.WINDOWPOS>(lParam);
            pos.flags |= Native.SWP_NOZORDER;
            System.Runtime.InteropServices.Marshal.StructureToPtr(pos, lParam, false);
        }
        return IntPtr.Zero;
    }

    private void ApplyExStyle()
    {
        long ex = Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE);
        ex = (ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE) & ~Native.WS_EX_APPWINDOW;
        // Deja pasar los clics: si ocupa la pantalla entera, o si está bloqueado y no tiene botones.
        bool passThrough = IsFull || (_cfg.Locked && !Widget.Interactive);
        ex = passThrough ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT;
        Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, ex);
    }

    private void Tick()
    {
        // Un programa maximizado tapa este monitor: no hace falta dibujar.
        bool covered = OnDesktop && _engine.IsMonitorCovered(Native.MonitorFromWindow(_hwnd, Native.MONITOR_DEFAULTTONEAREST));
        _view.Paused = covered;
        if (!IsMouseOver && !_busy && _hover.Opacity > 0) ShowHover(false);
    }

    // ------------------------------------------------------------------
    //  Ratón: resaltar, arrastrar y cambiar el tamaño
    // ------------------------------------------------------------------

    private void ShowHover(bool on)
    {
        double to = on && CanGrab ? 1 : 0;
        var d = new Duration(TimeSpan.FromMilliseconds(on ? 120 : 260));
        _hover.BeginAnimation(OpacityProperty, new DoubleAnimation(to, d));
        _label.BeginAnimation(OpacityProperty, new DoubleAnimation(to, d));
        _grip.BeginAnimation(OpacityProperty, new DoubleAnimation(to, d));
        _grip.IsHitTestVisible = to > 0;
    }

    // Arrastre propio, todo en píxeles de pantalla: posición del cursor (GetCursorPos) menos la del
    // momento en que se apretó el botón, aplicada a la posición inicial de la ventana. Sin DragMove
    // ni coordenadas WPF, así no hay saltos ni mezclas de DIP con píxeles.
    private bool _resizing;
    private Native.POINT _cursor0;
    private Native.RECT _rect0;

    /// <summary>Se está moviendo o cambiando de tamaño: el motor no debe reordenar ni tocar la ventana.</summary>
    public bool IsBusy => _busy;

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        if (!CanGrab || e.ClickCount > 1) return;
        if (!Native.GetCursorPos(out _cursor0) || !Native.GetWindowRect(_hwnd, out _rect0)) return;
        _resizing = e.OriginalSource is DependencyObject d && IsInside(d, _grip);
        _armed = true;
        if (_resizing)
        {
            // La esquina empieza a redimensionar en cuanto se aprieta.
            _busy = true;
            CaptureMouse();
            e.Handled = true;
        }
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_armed) return;
        if (e.LeftButton != MouseButtonState.Pressed) { EndGesture(); return; }
        if (!Native.GetCursorPos(out var p)) return;
        int dx = p.X - _cursor0.X, dy = p.Y - _cursor0.Y;

        if (!_busy)
        {
            // Un clic no es un arrastre hasta moverse unos píxeles (así los botones siguen funcionando).
            if (Math.Abs(dx) < 4 && Math.Abs(dy) < 4) return;
            _busy = true;
            CaptureMouse();
        }

        _zByUs = true;
        if (_resizing)
        {
            int w = Math.Max(120, _rect0.Width + dx), h = Math.Max(50, _rect0.Height + dy);
            Native.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, w, h, Native.SWP_NOMOVE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }
        else
        {
            Native.SetWindowPos(_hwnd, IntPtr.Zero, _rect0.Left + dx, _rect0.Top + dy, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }
        _zByUs = false;
        e.Handled = true;
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        bool wasBusy = _busy;
        EndGesture();
        if (wasBusy) e.Handled = true; // un arrastre no cuenta como clic en el widget
    }

    private void EndGesture()
    {
        if (!_armed && !_busy) return;
        bool wasBusy = _busy;
        _armed = false;
        _busy = false;
        _resizing = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (wasBusy) SaveRect();
        if (!IsMouseOver) ShowHover(false);
    }

    private static bool IsInside(DependencyObject d, DependencyObject ancestor)
    {
        for (var x = d; x != null; x = VisualTreeHelper.GetParent(x))
            if (x == ancestor) return true;
        return false;
    }

    private void SaveRect()
    {
        if (IsFull || !Native.GetWindowRect(_hwnd, out var r) || r.Width < 60 || r.Height < 40) return;
        _cfg.X = r.Left; _cfg.Y = r.Top; _cfg.Width = r.Width; _cfg.Height = r.Height;
        PushToBottom();
        Moved?.Invoke(this);
    }

    /// <summary>Cierra la ventana. Con <paramref name="fade"/> se desvanece antes (al apagar el widget).</summary>
    public void CloseByUs(bool fade = false)
    {
        if (_closingByUs) return;
        _closingByUs = true;
        _timer.Stop();
        if (!fade || !IsVisible)
        {
            _view.Detach();
            Close();
            return;
        }
        // Mientras se desvanece no se puede agarrar ni recibe clics.
        IsHitTestVisible = false;
        if (_hwnd != IntPtr.Zero)
            Native.SetWindowLong(_hwnd, Native.GWL_EXSTYLE, Native.GetWindowLong(_hwnd, Native.GWL_EXSTYLE) | WS_EX_TRANSPARENT);
        var anim = new DoubleAnimation(0, new Duration(TimeSpan.FromMilliseconds(IsFull ? 400 : 240)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
        };
        anim.Completed += (_, _) =>
        {
            _view.Detach();
            Close();
        };
        _root.BeginAnimation(OpacityProperty, anim);
        if (_root.RenderTransform is ScaleTransform z && !z.IsFrozen && !IsFull)
        {
            z.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, anim.Duration));
            z.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, anim.Duration));
        }
    }
}
