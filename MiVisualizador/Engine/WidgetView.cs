using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MiVisualizador.Effects;
using MiVisualizador.Widgets;

namespace MiVisualizador;

/// <summary>
/// Dibuja un widget. Se engancha al motor solo mientras está visible, así las vistas previas
/// del panel no gastan nada cuando el panel está cerrado o la tarjeta queda fuera de la vista.
/// </summary>
internal class WidgetView : FrameworkElement
{
    private readonly VisualEngine _engine;
    private readonly VisualContext _ctx = new();
    private bool _attached;
    private double _sinceDraw;

    public DesktopWidget? Widget { get; set; }
    /// <summary>Fondo opcional (las vistas previas del panel lo usan).</summary>
    public Brush? Backdrop { get; set; }
    /// <summary>Paleta fija; null = la del motor.</summary>
    public Palette? PaletteOverride { get; set; }
    /// <summary>Máximo de fotogramas por segundo de esta vista (0 = los del motor).</summary>
    public double MaxFps { get; set; }
    /// <summary>Tamaño "real" del widget: la vista previa lo dibuja a ese tamaño y lo encoge.</summary>
    public Size? DesignSize { get; set; }
    public bool Paused { get; set; }

    public VisualContext Context => _ctx;

    public WidgetView(VisualEngine engine, DesktopWidget? widget = null)
    {
        _engine = engine;
        Widget = widget;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
        IsVisibleChanged += (_, _) => Attach(IsVisible);
        Unloaded += (_, _) => Attach(false);
        Loaded += (_, _) => Attach(IsVisible);
    }

    private void Attach(bool on)
    {
        if (on == _attached) return;
        _attached = on;
        if (on)
        {
            _engine.Frame += OnFrame;
            _engine.AddUser(this);
        }
        else
        {
            _engine.Frame -= OnFrame;
            _engine.RemoveUser(this);
        }
    }

    public void Detach() => Attach(false);

    /// <summary>Si devuelve false, la vista no se actualiza (p. ej. está fuera de la parte visible del panel).</summary>
    public Func<bool>? ShouldDraw { get; set; }

    private void OnFrame()
    {
        var w = Widget;
        if (w == null || Paused) return;
        _sinceDraw += _engine.Dt;
        if (MaxFps > 0 && _sinceDraw < 1.0 / MaxFps - 0.004) return;
        if (ShouldDraw != null && !ShouldDraw()) return;
        double elapsed = Math.Min(_sinceDraw, 0.1);
        _sinceDraw = 0;
        Prepare();
        if (_ctx.Width < 4 || _ctx.Height < 4) return;
        _ctx.Dt = elapsed;
        try { w.Update(_ctx); } catch { }
        InvalidateVisual();
    }

    private void Prepare()
    {
        _engine.Fill(_ctx);
        if (PaletteOverride != null) _ctx.Palette = PaletteOverride;
        var s = DesignSize ?? new Size(ActualWidth, ActualHeight);
        _ctx.Width = s.Width;
        _ctx.Height = s.Height;
        _ctx.PixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2) return;
        if (Backdrop != null) dc.DrawRectangle(Backdrop, null, new Rect(0, 0, w, h));
        var widget = Widget;
        if (widget == null) return;
        if (_ctx.Audio == null) Prepare();

        if (DesignSize is Size ds && ds.Width > 0 && ds.Height > 0)
        {
            // Dibuja a tamaño real y encoge para que la vista previa se vea igual que en el escritorio.
            double k = Math.Min(w / ds.Width, h / ds.Height);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.PushTransform(new TranslateTransform((w - ds.Width * k) / 2, (h - ds.Height * k) / 2));
            dc.PushTransform(new ScaleTransform(k, k));
            try { widget.Render(dc, _ctx, new Rect(0, 0, ds.Width, ds.Height)); } catch { }
            dc.Pop();
            dc.Pop();
            dc.Pop();
            return;
        }
        try { widget.Render(dc, _ctx, new Rect(0, 0, w, h)); } catch { }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var w = Widget;
        if (w == null || !w.Interactive) return;
        var p = e.GetPosition(this);
        if (DesignSize is Size ds && ds.Width > 0)
        {
            double k = Math.Min(ActualWidth / ds.Width, ActualHeight / ds.Height);
            p = new Point((p.X - (ActualWidth - ds.Width * k) / 2) / k, (p.Y - (ActualHeight - ds.Height * k) / 2) / k);
        }
        try
        {
            if (w.OnClick(p, _ctx)) e.Handled = true;
        }
        catch { }
    }
}
