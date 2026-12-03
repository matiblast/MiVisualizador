using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using MiVisualizador.Ui;
using static MiVisualizador.Ui.U;

namespace MiVisualizador;

/// <summary>
/// El panel: una ventana con todas las opciones. Barra lateral con Widgets, Audio,
/// Pantalla completa, Perfiles y Sistema; cada página se construye al entrar.
/// </summary>
internal sealed partial class PanelWindow : Window
{
    private readonly Controller _app;
    private readonly ScrollViewer _scroll;
    private readonly ContentControl _page;
    private readonly RadioButton[] _nav;
    private readonly TextBlock _statePill;
    private readonly WidgetView _miniArt;
    private string _current = "widgets";
    private bool _syncingNav;
    private string? _detailId;
    private Button? _lockBtn;

    /// <summary>Abre directamente los ajustes de un widget (doble clic sobre él en el escritorio).</summary>
    public void OpenWidget(string id)
    {
        _detailId = id;
        Show("widgets");
    }

    private AppSettings Settings => _app.Settings;
    private VisualEngine Engine => _app.Engine;

    public PanelWindow(Controller app)
    {
        _app = app;
        Title = "MiVisualizador";
        Width = 1100;
        Height = 1000;
        MinWidth = 860;
        MinHeight = 560;
        var area = SystemParameters.WorkArea;
        Height = Math.Min(Height, area.Height - 20);
        Width = Math.Min(Width, area.Width - 20);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = B("B.Bg");
        FontFamily = (FontFamily)FindResource("F.Ui");
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        UseLayoutRounding = true;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 46,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        root.RowDefinitions.Add(new RowDefinition());

        // ---- Barra de título ----
        var bar = new Grid { Background = B("B.Side") };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(Logo());
        brand.Children.Add(T("MiVisualizador", 13.5, "B.Text", FontWeights.SemiBold, new Thickness(9, 0, 10, 0)));
        var pill = Pill("");
        _statePill = (TextBlock)pill.Child;
        brand.Children.Add(pill);
        bar.Children.Add(brand);
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0) };
        var min = IconButton("", "Minimizar", () => WindowState = WindowState.Minimized, 10);
        var close = IconButton("", "Cerrar (los widgets siguen funcionando)", Close, 10);
        WindowChrome.SetIsHitTestVisibleInChrome(min, true);
        WindowChrome.SetIsHitTestVisibleInChrome(close, true);
        right.Children.Add(min);
        right.Children.Add(close);
        Grid.SetColumn(right, 2);
        bar.Children.Add(right);
        bar.Children.Add(new Border { Height = 1, Background = B("B.Line"), VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false });
        Grid.SetColumnSpan(bar.Children[^1], 3);
        root.Children.Add(bar);

        // ---- Barra lateral y página ----
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
        body.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var side = new DockPanel { Background = B("B.Side"), LastChildFill = false };
        var sideLine = new Border { Width = 1, Background = B("B.Line"), HorizontalAlignment = HorizontalAlignment.Right };
        body.Children.Add(side);
        body.Children.Add(sideLine);

        var nav = new StackPanel { Margin = new Thickness(10, 12, 10, 0) };
        DockPanel.SetDock(nav, Dock.Top);
        _nav = new[]
        {
            NavItem("widgets", "", "Widgets"),
            NavItem("audio", "", "Audio"),
            NavItem("fullscreen", "", "Pantalla completa"),
            NavItem("profiles", "", "Perfiles"),
            NavItem("system", "", "Sistema"),
        };
        foreach (var n in _nav) nav.Children.Add(n);
        side.Children.Add(nav);

        // Abajo: la canción que suena, con su portada.
        _miniArt = new WidgetView(Engine, new NowPlayingMini()) { Height = 58 };
        var nowCard = new Border
        {
            Background = B("B.Card"),
            BorderBrush = B("B.Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10),
            Margin = new Thickness(10, 0, 10, 8),
            Child = _miniArt,
        };
        var moveBtn = Button(_app.AllLocked ? "Desbloquear widgets" : "Bloquear widgets", () => _app.SetLockAll(!_app.AllLocked), false, "");
        _lockBtn = moveBtn;
        moveBtn.Margin = new Thickness(10, 0, 10, 14);
        DockPanel.SetDock(moveBtn, Dock.Bottom);
        DockPanel.SetDock(nowCard, Dock.Bottom);
        side.Children.Add(moveBtn);
        side.Children.Add(nowCard);

        _page = new ContentControl();
        _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _page,
            Focusable = false,
        };
        Grid.SetColumn(_scroll, 1);
        body.Children.Add(_scroll);

        Content = new Border { Background = B("B.Bg"), BorderBrush = B("B.Line"), BorderThickness = new Thickness(1), Child = root };

        _app.Changed += OnAppChanged;
        Closed += (_, _) => _app.Changed -= OnAppChanged;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _detailId != null) { _detailId = null; Show(_current); }
        };
        UpdateStatePill();
        Show("widgets");
    }

    private RadioButton NavItem(string id, string glyph, string text)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var ic = Icon(glyph, 14);
        ic.Foreground = null; // hereda el color del botón
        ic.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(RadioButton), 1),
        });
        ic.Margin = new Thickness(0, 0, 12, 0);
        ic.Width = 16;
        sp.Children.Add(ic);
        sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var rb = new RadioButton { Style = S("Nav"), GroupName = "nav", Content = sp, Tag = id };
        rb.Checked += (_, _) =>
        {
            if (_syncingNav) return;
            if (_current != id || _detailId != null)
            {
                _detailId = null;
                Show(id);
            }
        };
        return rb;
    }

    private static FrameworkElement Logo()
    {
        // Cinco barras con degradado: el mismo dibujo que el icono de la bandeja.
        var c = new Canvas { Width = 22, Height = 18 };
        int[] h = { 7, 12, 17, 10, 14 };
        var brush = new LinearGradientBrush(Color.FromRgb(0x3D, 0xF5, 0xC8), Color.FromRgb(0xA8, 0x55, 0xF7), 0);
        for (int i = 0; i < h.Length; i++)
        {
            var r = new System.Windows.Shapes.Rectangle { Width = 3, Height = h[i], RadiusX = 1.5, RadiusY = 1.5, Fill = brush };
            Canvas.SetLeft(r, i * 4.5);
            Canvas.SetTop(r, 18 - h[i]);
            c.Children.Add(r);
        }
        return c;
    }

    private void UpdateStatePill()
    {
        _statePill.Text = !Settings.Visible ? "widgets ocultos"
            : Settings.ActiveProfile.Length > 0 ? "perfil: " + Settings.ActiveProfile
            : "en el escritorio";
    }

    private void OnAppChanged()
    {
        UpdateStatePill();
        if (_lockBtn?.Content is StackPanel sp && sp.Children.Count == 2 && sp.Children[1] is TextBlock tb)
            tb.Text = _app.AllLocked ? "Desbloquear widgets" : "Bloquear widgets";
        // Cambios desde fuera (perfil, pantalla completa): se reconstruye la página actual.
        if (!IsKeyboardFocusWithin || _current != "profiles") Show(_current, keepScroll: true);
    }

    public void Show(string id, bool keepScroll = false)
    {
        double offset = _scroll.VerticalOffset;
        _current = id;
        _syncingNav = true;
        foreach (var n in _nav)
            if ((string)n.Tag == id && n.IsChecked != true) n.IsChecked = true;
        _syncingNav = false;

        FrameworkElement page = id switch
        {
            "audio" => AudioPage(),
            "fullscreen" => FullscreenPage(),
            "profiles" => ProfilesPage(),
            "system" => SystemPage(),
            _ => _detailId != null ? DetailPage(_detailId) : WidgetsPage(),
        };
        page.Margin = new Thickness(32, 26, 32, 40);
        _page.Content = page;
        UpdateStatePill();
        _scroll.UpdateLayout();
        _scroll.ScrollToVerticalOffset(keepScroll ? offset : 0);
    }

    /// <summary>¿Se ve este elemento dentro de la zona con scroll? Las vistas previas ocultas no se dibujan.</summary>
    /// <summary>Solo para las capturas de prueba: dibuja todas las vistas previas aunque no se vean.</summary>
    public bool ForceDrawAll { get; set; }
    public FrameworkElement? CurrentPage => _page.Content as FrameworkElement;

    public void OpenDetailForShots(string id)
    {
        _detailId = id;
        Show("widgets");
    }

    private bool InView(FrameworkElement el)
    {
        if (ForceDrawAll) return true;
        if (!el.IsVisible || !IsVisible || WindowState == WindowState.Minimized) return false;
        try
        {
            var p = el.TranslatePoint(new Point(0, 0), _scroll);
            return p.Y + el.ActualHeight > -20 && p.Y < _scroll.ViewportHeight + 20;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Vista previa en vivo de un widget, que solo se dibuja si se ve.</summary>
    private WidgetView Preview(Widgets.DesktopWidget w, double height, double fps = 30, Brush? backdrop = null, Size? design = null)
    {
        var v = new WidgetView(Engine, w)
        {
            Height = height,
            MaxFps = fps,
            Backdrop = backdrop ?? B("B.Preview"),
            DesignSize = design ?? w.DefaultSize,
            ClipToBounds = true,
        };
        v.ShouldDraw = () => InView(v);
        return v;
    }
}

/// <summary>La canción que suena, en pequeño, para la barra lateral del panel.</summary>
internal sealed class NowPlayingMini : Widgets.DesktopWidget
{
    public override string Id => "_mini";
    public override string Name => "";
    public override string Group => "";

    public override void Render(DrawingContext dc, Effects.VisualContext c, Rect b)
    {
        double s = Math.Min(b.Height, 46);
        var art = new Rect(b.X, b.Y + (b.Height - s) / 2, s, s);
        dc.PushClip(new RectangleGeometry(art, 6, 6));
        if (c.Art != null) dc.DrawImage(c.Art, art);
        else dc.DrawRectangle(new LinearGradientBrush(c.Palette[1], c.Palette[3], 45), null, art);
        dc.Pop();
        double x = art.Right + 10, w = b.Right - x;
        bool playing = c.Media?.IsPlaying == true;
        var state = Effects.Paint.Text(c.Media == null ? "NADA SONANDO" : playing ? "SONANDO" : "EN PAUSA", 9.5,
            Effects.Paint.Brush(c.Palette[0], 0.9), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: w);
        var title = Effects.Paint.Text(c.Media?.Title ?? "Pon música", 12.5, Effects.Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: w);
        var artist = Effects.Paint.Text(c.Artist, 11, Effects.Paint.Brush(Color.FromRgb(0x8E, 0x8C, 0x99)), c.PixelsPerDip, maxWidth: w);
        double y = b.Y + (b.Height - state.Height - title.Height - artist.Height - 2) / 2;
        dc.DrawText(state, new Point(x, y));
        dc.DrawText(title, new Point(x, y + state.Height));
        dc.DrawText(artist, new Point(x, y + state.Height + title.Height + 2));
        // Mini barras que se mueven.
        for (int i = 0; i < 12; i++)
        {
            double v = c.Audio.Bars[8 + i * 4];
            double h = 2 + v * 10;
            dc.DrawRectangle(Effects.Paint.Brush(c.Palette.Sample(i / 11.0), 0.9), null, new Rect(b.Right - 48 + i * 4, b.Y + 6 + 10 - h, 2.5, h));
        }
    }
}
