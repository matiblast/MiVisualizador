using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MiVisualizador.Effects;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>
/// La escena de pantalla completa: portada difuminada o agujero negro de fondo, la portada al centro,
/// el visualizador, ondas con cada golpe de bajo y el título arriba a la izquierda.
/// Es un widget para poder dibujarla igual en la ventana y en la vista previa del panel.
/// </summary>
internal sealed class FullscreenScene : DesktopWidget
{
    public sealed record StyleOption(string Name, string EffectId, int Mode);

    public static readonly StyleOption[] Styles =
    {
        new("Igual que el widget", "", 0),
        new("Barras", "bars", 0),
        new("Espejo", "bars", 1),
        new("Bloques", "bars", 2),
        new("Anillo", "orb", 1),
        new("Halo", "scope", 2),
        new("Onda", "scope", 0),
        new("Esfera", "orb", 0),
        new("Partículas", "particles", 0),
        new("Estrellas", "starfield", 0),
    };

    private readonly VisualEngine _engine;
    private readonly FullscreenConfig _cfg;
    private readonly VisualContext _fx = new();
    private Effect? _effect;
    private string _effectKey = "";
    private readonly List<(double Age, double Strength)> _ripples = new();
    private double _hole;

    public FullscreenScene(VisualEngine engine, FullscreenConfig cfg)
    {
        _engine = engine;
        _cfg = cfg;
    }

    public override string Id => "fullscreen";
    public override string Name => "Pantalla completa";
    public override string Group => "";
    public override Size DefaultSize => new(1600, 900);

    /// <summary>El estilo que se usa de verdad ("Igual que el widget" = el primer visualizador encendido).</summary>
    public (string EffectId, int Mode) ResolveStyle()
    {
        var opt = Styles[Math.Clamp(_cfg.Style, 0, Styles.Length - 1)];
        return opt.EffectId.Length > 0 ? (opt.EffectId, opt.Mode) : SameAsWidget();
    }

    /// <summary>El primer visualizador encendido en el escritorio (o Espejo si no hay ninguno).</summary>
    public (string EffectId, int Mode) SameAsWidget()
    {
        var first = _engine.Settings.Widgets.Where(w => w.On).OrderBy(w => w.Order)
            .FirstOrDefault(w => EffectCatalog.All.Any(e => e.Id == w.Id) && w.Id is not ("vinyl" or "cassette" or "cd" or "neon" or "glitch"));
        return first != null ? (first.Id, first.Mode) : ("bars", 1);
    }

    public static string StyleLabel(VisualEngine engine, FullscreenScene? scene, int style)
    {
        var opt = Styles[Math.Clamp(style, 0, Styles.Length - 1)];
        if (opt.EffectId.Length > 0 || scene == null) return opt.Name;
        var (id, mode) = scene.SameAsWidget();
        var e = EffectCatalog.Find(id);
        return $"{opt.Name} ({e.Name}{(e.Modes.Length > 1 ? " · " + e.Modes[Math.Clamp(mode, 0, e.Modes.Length - 1)] : "")})";
    }

    private void EnsureEffect()
    {
        var (id, mode) = ResolveStyle();
        string key = id + ":" + mode;
        if (key == _effectKey && _effect != null) return;
        _effectKey = key;
        _effect = EffectCatalog.Find(id).Create();
        _effect.Mode = mode;
    }

    private bool Circular => _effectKey.StartsWith("orb") || _effectKey == "scope:2" || _effectKey.StartsWith("particles") || _effectKey.StartsWith("starfield");

    public override void Update(VisualContext c)
    {
        EnsureEffect();
        Copy(c);
        var r = EffectRect(c.Width, c.Height);
        _fx.Width = r.Width;
        _fx.Height = r.Height;
        try { _effect!.Update(_fx); } catch { }

        if (_cfg.Ripples && c.Audio.Beat) _ripples.Add((0, 0.5 + c.Audio.Bass * 0.5));
        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            var (age, s) = _ripples[i];
            age += c.Dt;
            if (age > 1.6) _ripples.RemoveAt(i);
            else _ripples[i] = (age, s);
        }
        _hole += c.Dt * (0.15 + c.Audio.Volume * 0.6);
    }

    private void Copy(VisualContext c)
    {
        _fx.Audio = c.Audio; _fx.Media = c.Media; _fx.Art = c.Art; _fx.Dt = c.Dt; _fx.Time = c.Time;
        _fx.PixelsPerDip = c.PixelsPerDip;
        _fx.Palette = _engine.PaletteFor(_cfg.Colors);
    }

    private Rect EffectRect(double w, double h)
    {
        if (Circular) return new Rect(0, 0, w, h);
        return _cfg.Layout == "cover" ? new Rect(0, h * 0.72, w, h * 0.28) : new Rect(0, h * 0.6, w, h * 0.4);
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        EnsureEffect();
        Copy(c);
        double w = b.Width, h = b.Height;
        dc.PushTransform(new TranslateTransform(b.X, b.Y));
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));

        bool coverLayout = _cfg.Layout == "cover";
        double coverR = coverLayout ? h * 0.24 : (Circular ? Math.Min(w, h) * 0.2 : h * 0.15);
        var center = new Point(w / 2, coverLayout ? h * 0.44 : (Circular ? h / 2 : h * 0.4));

        DrawBackground(dc, c, w, h, center, coverR);

        // Visualizador.
        var er = EffectRect(w, h);
        _fx.Width = er.Width;
        _fx.Height = er.Height;
        dc.PushTransform(new TranslateTransform(er.X, er.Y));
        if (!Circular) dc.PushOpacityMask(BandMask(er.Size));
        try { _effect!.Render(dc, _fx); } catch { }
        if (!Circular) dc.Pop();
        dc.Pop();

        // Ondas que salen de la portada.
        foreach (var (age, s) in _ripples)
        {
            double t = age / 1.6;
            double rr = coverR * (1 + t * 1.8);
            dc.DrawEllipse(null, Paint.Pen(_fx.Palette[1], (1 - t) * 0.55 * s, 2 + (1 - t) * 4), center, rr, rr);
        }

        // Portada.
        if (coverLayout)
        {
            var rect = new Rect(center.X - coverR, center.Y - coverR, coverR * 2, coverR * 2);
            dc.DrawRoundedRectangle(Paint.Brush(Colors.Black, 0.5), null, new Rect(rect.X + 6, rect.Y + 10, rect.Width, rect.Height), 14, 14);
            dc.PushClip(new RectangleGeometry(rect, 12, 12));
            if (c.Art != null) dc.DrawImage(c.Art, rect);
            else dc.DrawRectangle(new LinearGradientBrush(_fx.Palette[0], _fx.Palette[3], 45), null, rect);
            dc.Pop();
        }
        else
        {
            double pulse = 1 + c.Audio.BeatPulse * 0.03;
            dc.DrawEllipse(Paint.Brush(Colors.Black, 0.5), null, new Point(center.X, center.Y + 8), coverR * pulse, coverR * pulse);
            var clip = new EllipseGeometry(center, coverR * pulse, coverR * pulse);
            dc.PushClip(clip);
            if (c.Art != null) dc.DrawImage(c.Art, new Rect(center.X - coverR * pulse, center.Y - coverR * pulse, coverR * 2 * pulse, coverR * 2 * pulse));
            else dc.DrawRectangle(new RadialGradientBrush(_fx.Palette[0], _fx.Palette[3]), null, new Rect(0, 0, w, h));
            dc.Pop();
            dc.DrawEllipse(null, Paint.Pen(Colors.White, 0.25, 1.5), center, coverR * pulse, coverR * pulse);
        }

        // Título arriba a la izquierda.
        double ts = Math.Max(14, h * 0.032);
        var title = Paint.Text(c.Title, ts, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.Bold, "Segoe UI Variable Display", w * 0.6);
        var artist = Paint.Text(c.Artist, ts * 0.62, Paint.Brush(Colors.White, 0.7), c.PixelsPerDip, null, "Segoe UI", w * 0.6);
        dc.DrawText(title, new Point(h * 0.05, h * 0.05));
        dc.DrawText(artist, new Point(h * 0.05, h * 0.05 + title.Height + 2));

        dc.Pop();
        dc.Pop();
    }

    private void DrawBackground(DrawingContext dc, VisualContext c, double w, double h, Point center, double coverR)
    {
        if (_cfg.Background == "blackhole")
        {
            // Anillo de luz alrededor de la portada y remolinos tenues.
            var glow = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new(Colors.Transparent, 0.45),
                    new(Palette.WithAlpha(Colors.White, 0.55 + c.Audio.Bass * 0.3), 0.52),
                    new(Palette.WithAlpha(_fx.Palette[1], 0.18), 0.62),
                    new(Colors.Transparent, 1),
                });
            glow.Freeze();
            dc.DrawEllipse(glow, null, center, coverR * 2.1, coverR * 2.1);
            for (int k = 0; k < 14; k++)
            {
                double a0 = _hole + k * Math.PI * 2 / 14;
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    double r0 = coverR * 1.3, r1 = Math.Max(w, h) * 0.75;
                    ctx.BeginFigure(new Point(center.X + Math.Cos(a0) * r0, center.Y + Math.Sin(a0) * r0), false, false);
                    ctx.BezierTo(
                        new Point(center.X + Math.Cos(a0 + 0.8) * r1 * 0.4, center.Y + Math.Sin(a0 + 0.8) * r1 * 0.4),
                        new Point(center.X + Math.Cos(a0 + 1.4) * r1 * 0.7, center.Y + Math.Sin(a0 + 1.4) * r1 * 0.7),
                        new Point(center.X + Math.Cos(a0 + 1.9) * r1, center.Y + Math.Sin(a0 + 1.9) * r1), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(null, Paint.Pen(Colors.White, 0.05 + c.Audio.Treble * 0.08, 1.2), g);
            }
            return;
        }

        var tiny = _engine.ArtTiny;
        if (tiny != null)
        {
            double side = Math.Max(w, h) * 1.1;
            dc.PushOpacity(0.55);
            AlbumBackdropWidget.DrawBlurred(dc, tiny, new Rect((w - side) / 2, (h - side) / 2, side, side));
            dc.Pop();
            dc.DrawRectangle(Paint.Brush(Colors.Black, 0.35), null, new Rect(0, 0, w, h));
        }
        else
        {
            var g = new RadialGradientBrush(Palette.WithAlpha(_fx.Palette[2], 0.25), Colors.Transparent);
            g.Freeze();
            dc.DrawEllipse(g, null, center, w * 0.5, h * 0.5);
        }
    }

    private Brush? _band;
    private Size _bandSize;

    private Brush BandMask(Size s)
    {
        if (_band != null && _bandSize == s) return _band;
        _bandSize = s;
        _band = Paint.Freeze(new LinearGradientBrush(
            new GradientStopCollection { new(Colors.Transparent, 0), new(Colors.Black, 0.25), new(Colors.Black, 1) },
            new Point(0, 0), new Point(0, s.Height)) { MappingMode = BrushMappingMode.Absolute });
        return _band;
    }
}

/// <summary>Ventana de pantalla completa con teclas y controles que desaparecen con el ratón quieto.</summary>
internal sealed class FullscreenWindow : Window
{
    private readonly VisualEngine _engine;
    private readonly FullscreenConfig _cfg;
    private readonly Action _saveAndRefresh;
    private readonly WidgetView _view;
    private readonly FullscreenScene _scene;
    private readonly Border _controls;
    private readonly TextBlock _playGlyph;
    private readonly TextBlock _toast;
    private readonly Canvas _overlay;
    private readonly DispatcherTimer _idle;
    private Point _lastMouse;

    public FullscreenWindow(VisualEngine engine, Action saveAndRefresh, Func<string, DesktopWidget?> createWidget)
    {
        _engine = engine;
        _cfg = engine.Settings.Fullscreen;
        _saveAndRefresh = saveAndRefresh;
        _scene = new FullscreenScene(engine, _cfg);

        Title = "MiVisualizador · Pantalla completa";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Background = Brushes.Black;
        Topmost = true;
        ShowInTaskbar = false;

        _view = new WidgetView(engine, _scene);
        _overlay = new Canvas();

        // Controles abajo: anterior, reproducir/pausar y siguiente.
        _playGlyph = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 20, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        controls.Children.Add(MediaButton("", 44, () => engine.Media.Previous()));
        var play = MediaButton("", 58, () => engine.Media.TogglePlayPause());
        ((Border)play.Child).Child = _playGlyph;
        controls.Children.Add(play);
        controls.Children.Add(MediaButton("", 44, () => engine.Media.Next()));
        _controls = new Border
        {
            Child = controls,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 48),
            Padding = new Thickness(14, 8, 14, 8),
            CornerRadius = new CornerRadius(40),
            Background = new SolidColorBrush(Color.FromArgb(0x66, 0x10, 0x10, 0x16)),
        };

        _toast = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 15,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 36, 44, 0),
            Opacity = 0,
        };

        var root = new Grid();
        root.Children.Add(_view);
        root.Children.Add(_overlay);
        root.Children.Add(_controls);
        root.Children.Add(_toast);
        Content = root;

        _idle = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        _idle.Tick += (_, _) => { _idle.Stop(); Fade(_controls, 0); Cursor = Cursors.None; };
        MouseMove += (_, e) =>
        {
            var p = e.GetPosition(this);
            if ((p - _lastMouse).Length < 2) return;
            _lastMouse = p;
            Cursor = null;
            Fade(_controls, 1);
            _idle.Stop();
            _idle.Start();
        };
        KeyDown += OnKey;
        engine.SongChanged += UpdatePlayGlyph;
        Closed += (_, _) =>
        {
            engine.SongChanged -= UpdatePlayGlyph;
            _idle.Stop();
            _view.Detach();
            foreach (var v in _overlay.Children.OfType<WidgetView>()) v.Detach();
        };
        Loaded += (_, _) =>
        {
            BuildOverlay(createWidget);
            _idle.Start();
        };
        UpdatePlayGlyph();
    }

    public void ShowOnMonitor()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var s = screens[Math.Clamp(_cfg.Monitor, 0, screens.Length - 1)];
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Show();
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height,
            Native.SWP_SHOWWINDOW | Native.SWP_FRAMECHANGED);
        Activate();
        Focus();
    }

    /// <summary>Los widgets elegidos flotan encima, en el mismo lugar relativo que en el escritorio.</summary>
    private void BuildOverlay(Func<string, DesktopWidget?> create)
    {
        if (!_cfg.BringWidgets) return;
        var screens = System.Windows.Forms.Screen.AllScreens;
        var mon = screens[Math.Clamp(_cfg.Monitor, 0, screens.Length - 1)].Bounds;
        double k = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
        foreach (var id in _cfg.Overlay)
        {
            var cfg = _engine.Settings.Widgets.FirstOrDefault(w => w.Id == id);
            var widget = create(id);
            if (widget == null || widget.Group == "Pantalla completa") continue;
            widget.Mode = cfg?.Mode ?? 0;
            double width = (cfg?.Width > 0 ? cfg.Width : widget.DefaultSize.Width) * k;
            double height = (cfg?.Height > 0 ? cfg.Height : widget.DefaultSize.Height) * k;
            double left, top;
            if (_cfg.OverlayPos.TryGetValue(id, out var pos) && pos.Length == 4)
            {
                // Su sitio propio en la pantalla completa (no cambia el del escritorio).
                left = pos[0] * ActualWidth; top = pos[1] * ActualHeight;
                width = Math.Max(80, pos[2] * ActualWidth); height = Math.Max(40, pos[3] * ActualHeight);
            }
            else
            {
                double fx = cfg != null && cfg.Width > 0 ? (double)(cfg.X - mon.X) / Math.Max(1, mon.Width - cfg.Width) : 0.5;
                double fy = cfg != null && cfg.Height > 0 ? (double)(cfg.Y - mon.Y) / Math.Max(1, mon.Height - cfg.Height) : 0.5;
                left = Math.Clamp(fx, 0, 1) * Math.Max(0, ActualWidth - width);
                top = Math.Clamp(fy, 0, 1) * Math.Max(0, ActualHeight - height);
            }
            var v = new WidgetView(_engine, widget) { Opacity = cfg?.Opacity ?? 1 };
            var holder = Draggable(id, v, width, height);
            Canvas.SetLeft(holder, left);
            Canvas.SetTop(holder, top);
            _overlay.Children.Add(holder);
        }
    }

    /// <summary>
    /// Envuelve un widget para poder arrastrarlo y cambiarle el tamaño en la pantalla completa.
    /// Al soltar se guarda su sitio aquí, sin tocar su posición en el escritorio.
    /// </summary>
    private FrameworkElement Draggable(string id, WidgetView view, double width, double height)
    {
        var frame = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            BorderBrush = Brushes.Transparent,
            IsHitTestVisible = false,
        };
        var grip = new System.Windows.Controls.Primitives.Thumb
        {
            Width = 18, Height = 18, Opacity = 0, Cursor = Cursors.SizeNWSE,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Template = GripTemplate(),
        };
        var holder = new Grid { Width = width, Height = height, Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), Cursor = Cursors.SizeAll };
        holder.Children.Add(view);
        holder.Children.Add(frame);
        holder.Children.Add(grip);

        void Hover(bool on)
        {
            frame.BorderBrush = on ? new SolidColorBrush(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent;
            grip.Opacity = on ? 1 : 0;
        }
        void SavePos()
        {
            if (ActualWidth < 1 || ActualHeight < 1) return;
            _cfg.OverlayPos[id] = new[]
            {
                Canvas.GetLeft(holder) / ActualWidth, Canvas.GetTop(holder) / ActualHeight,
                holder.Width / ActualWidth, holder.Height / ActualHeight,
            };
            _saveAndRefresh();
        }

        holder.MouseEnter += (_, _) => Hover(true);
        holder.MouseLeave += (_, _) => { if (!holder.IsMouseCaptured && !grip.IsDragging) Hover(false); };
        Point start = default, origin = default;
        holder.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && IsInside(d, grip)) return;
            start = e.GetPosition(_overlay);
            origin = new Point(Canvas.GetLeft(holder), Canvas.GetTop(holder));
            holder.CaptureMouse();
            e.Handled = true;
        };
        holder.MouseMove += (_, e) =>
        {
            if (!holder.IsMouseCaptured) return;
            var p = e.GetPosition(_overlay);
            Canvas.SetLeft(holder, Math.Clamp(origin.X + p.X - start.X, -holder.Width * 0.5, ActualWidth - holder.Width * 0.5));
            Canvas.SetTop(holder, Math.Clamp(origin.Y + p.Y - start.Y, -holder.Height * 0.5, ActualHeight - holder.Height * 0.5));
        };
        holder.MouseLeftButtonUp += (_, _) =>
        {
            if (!holder.IsMouseCaptured) return;
            holder.ReleaseMouseCapture();
            SavePos();
        };
        grip.DragDelta += (_, e) =>
        {
            holder.Width = Math.Max(80, holder.Width + e.HorizontalChange);
            holder.Height = Math.Max(40, holder.Height + e.VerticalChange);
        };
        grip.DragCompleted += (_, _) => { SavePos(); if (!holder.IsMouseOver) Hover(false); };
        return holder;
    }

    private static ControlTemplate GripTemplate()
    {
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xFF, 0xFF)));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 0, 10, 0));
        return new ControlTemplate(typeof(System.Windows.Controls.Primitives.Thumb)) { VisualTree = f };
    }

    private static bool IsInside(DependencyObject d, DependencyObject ancestor)
    {
        for (var x = d; x != null; x = VisualTreeHelper.GetParent(x))
            if (x == ancestor) return true;
        return false;
    }

    private Border MediaButton(string glyph, double size, Action click)
    {
        var inner = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = size > 50 ? new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent,
            Child = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var outer = new Border { Child = inner, Margin = new Thickness(10, 0, 10, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent };
        outer.MouseLeftButtonUp += (_, _) => click();
        return outer;
    }

    private void UpdatePlayGlyph() => _playGlyph.Text = _engine.Song?.IsPlaying == true ? "" : "";

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                break;
            case Key.Space:
                _engine.Media.TogglePlayPause();
                break;
            case Key.Left:
                _engine.Media.Previous();
                break;
            case Key.Right:
                _engine.Media.Next();
                break;
            case Key.V:
                _cfg.Style = _cfg.Style % (FullscreenScene.Styles.Length - 1) + 1;
                Toast(FullscreenScene.Styles[_cfg.Style].Name);
                _saveAndRefresh();
                break;
            case Key.C:
                var ids = new List<string> { "cover" };
                ids.AddRange(Palette.Themes.Select(t => t.Id));
                int i = (ids.IndexOf(_cfg.Colors) + 1) % ids.Count;
                _cfg.Colors = ids[i];
                Toast(i == 0 ? "Colores de la portada" : Palette.Themes[i - 1].Name);
                _saveAndRefresh();
                break;
            case Key.A:
                _cfg.Layout = _cfg.Layout == "cover" ? "visualizer" : "cover";
                Toast(_cfg.Layout == "cover" ? "Portada" : "Visualizador");
                _saveAndRefresh();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void Toast(string text)
    {
        _toast.Text = text;
        var a = new DoubleAnimationUsingKeyFrames();
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1300))));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1800))));
        _toast.BeginAnimation(OpacityProperty, a);
    }

    private static void Fade(UIElement el, double to) =>
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(350)));
}
