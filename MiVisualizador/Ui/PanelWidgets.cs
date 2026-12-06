using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MiVisualizador.Effects;
using MiVisualizador.Ui;
using static MiVisualizador.Ui.U;

namespace MiVisualizador;

internal sealed partial class PanelWindow
{
    private string _search = "";

    // ------------------------------------------------------------------
    //  Página Widgets: "Tu escritorio"
    // ------------------------------------------------------------------

    private FrameworkElement WidgetsPage()
    {
        var page = new StackPanel();
        var all = WidgetRegistry.All;
        int on = Settings.Widgets.Count(w => w.On && WidgetRegistry.Find(w.Id) != null);
        page.Children.Add(PageHeader("Tu escritorio", $"{on} activos, {all.Count - on} más por probar"));

        var others = Controller.OtherWallpaperApps();
        if (others.Count > 0)
        {
            var warn = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Icon("\uE7BA", 15, "B.Accent");
            ic.Margin = new Thickness(0, 0, 12, 0);
            warn.Children.Add(ic);
            var texts = new StackPanel();
            texts.Children.Add(T(string.Join(" y ", others) + " también está dibujando en tu fondo", 13.5, "B.Text", FontWeights.SemiBold));
            texts.Children.Add(T("Las dos apps se van a encimar. Ciérrala desde su icono de la bandeja para ver bien tus widgets.", 12, "B.Sub", null, new Thickness(0, 2, 0, 0)));
            warn.Children.Add(texts);
            var wc = Card(warn, new Thickness(16, 12, 16, 12), new Thickness(0, 0, 0, 12));
            wc.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6D, 0x4A, 0xA8));
            page.Children.Add(wc);
        }
        page.Children.Add(RunningNow());

        // Buscador.
        var search = Field(_search, "Buscar un widget");
        search.Margin = new Thickness(0, 6, 0, 0);
        var groups = new StackPanel();
        search.TextChanged += (_, _) =>
        {
            _search = search.Text;
            FillGroups(groups);
        };
        var searchRow = new Grid();
        searchRow.Children.Add(search);
        var slash = Icon("", 13, "B.Dim");
        slash.HorizontalAlignment = HorizontalAlignment.Right;
        slash.Margin = new Thickness(0, 6, 12, 0);
        slash.IsHitTestVisible = false;
        searchRow.Children.Add(slash);
        page.Children.Add(searchRow);

        FillGroups(groups);
        page.Children.Add(groups);
        return page;
    }

    /// <summary>"Activos ahora": los widgets encendidos, el de arriba queda al frente.</summary>
    private Border RunningNow()
    {
        var stack = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = B("B.Accent"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(Caps("Activos ahora", new Thickness(0)));
        head.Children.Add(title);
        var hint = T("Con las flechas eliges qué queda al frente", 12, "B.Sub");
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(hint);
        stack.Children.Add(head);

        var active = Settings.Widgets.Where(w => w.On && WidgetRegistry.Find(w.Id) != null).OrderByDescending(w => w.Order).ToList();
        var rows = new Border { BorderBrush = B("B.Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
        var list = new StackPanel();
        rows.Child = list;
        if (active.Count == 0)
            list.Children.Add(T("Ningún widget en el escritorio. Enciende uno abajo.", 13, "B.Sub", null, new Thickness(14)));

        for (int i = 0; i < active.Count; i++)
        {
            var cfg = active[i];
            var entry = WidgetRegistry.Find(cfg.Id)!;
            var g = new Grid { Height = 54 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var grip = Icon("", 12, "B.Dim");
            grip.HorizontalAlignment = HorizontalAlignment.Center;
            g.Children.Add(grip);
            var num = T((i + 1).ToString(), 12, "B.Accent", FontWeights.SemiBold);
            num.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(num, 1);
            g.Children.Add(num);

            var w = entry.Create();
            w.Mode = cfg.Mode;
            var thumb = Preview(w, 40, 15);
            thumb.Width = 62;
            var thumbBox = new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = thumb, Margin = new Thickness(4, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(thumbBox, 2);
            g.Children.Add(thumbBox);

            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            names.Children.Add(T(entry.Name, 13.5, "B.Text", FontWeights.SemiBold));
            names.Children.Add(T(ModeName(entry, cfg.Mode) + PlacementNote(cfg), 11.5, "B.Sub"));
            names.MouseLeftButtonUp += (_, _) => OpenDetail(cfg.Id);
            Grid.SetColumn(names, 3);
            g.Children.Add(names);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 0) };
            var up = IconButton("", "Más al frente", () => { _app.MoveWidget(cfg.Id, 1); Show("widgets", true); });
            var down = IconButton("", "Más atrás", () => { _app.MoveWidget(cfg.Id, -1); Show("widgets", true); });
            up.IsEnabled = i > 0;
            down.IsEnabled = i < active.Count - 1;
            buttons.Children.Add(up);
            buttons.Children.Add(down);
            buttons.Children.Add(IconButton("", "Quitar del escritorio", () => { _app.SetWidgetOn(cfg.Id, false); Show("widgets", true); }, 13));
            Grid.SetColumn(buttons, 4);
            g.Children.Add(buttons);

            list.Children.Add(new Border
            {
                Child = g,
                BorderBrush = B("B.Line"),
                BorderThickness = new Thickness(0, 0, 0, i == active.Count - 1 ? 0 : 1),
            });
        }
        stack.Children.Add(rows);

        // Efectos de pantalla: atajos a Entornos y Mood sync.
        var fx = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        fx.Children.Add(T("Efectos de pantalla", 12, "B.Sub", null, new Thickness(0, 0, 10, 0)));
        fx.Children.Add(PillToggle("Entornos", Settings.Widget("environments").On, v => { _app.SetWidgetOn("environments", v); Show("widgets", true); }));
        fx.Children.Add(PillToggle("Brillo de pantalla", Settings.Widget("glow").On, v => { _app.SetWidgetOn("glow", v); Show("widgets", true); }));
        fx.Children.Add(PillToggle("Mood sync", Settings.MoodSync, v => { Settings.MoodSync = v; _app.RefreshLook(); }));
        stack.Children.Add(fx);

        var card = Card(stack);
        card.Background = new LinearGradientBrush(Color.FromRgb(0x1C, 0x15, 0x2A), Color.FromRgb(0x15, 0x15, 0x1A), 90);
        card.Margin = new Thickness(0, 0, 0, 16);
        return card;
    }

    private Border PillToggle(string text, bool on, Action<bool> changed)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(T(text, 12, "B.Text", FontWeights.SemiBold, new Thickness(0, 0, 8, 0)));
        var dot = Icon("", 11, on ? "B.Accent" : "B.Dim");
        sp.Children.Add(dot);
        var b = new Border
        {
            Child = sp,
            BorderBrush = on ? B("B.Accent") : B("B.Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(12, 5, 10, 5),
            Margin = new Thickness(0, 0, 8, 0),
            Background = on ? B("B.AccentSoft") : Brushes.Transparent,
            Cursor = Cursors.Hand,
        };
        b.MouseLeftButtonUp += (_, _) => changed(!on);
        return b;
    }

    private static string ModeName(WidgetRegistry.Entry e, int mode)
    {
        if (e.Id == "environments" && mode == 0 && EnvironmentWidget.LiveMood != null && Settings0?.Widget("environments").On == true)
            return $"Automático · {EnvironmentWidget.LiveMood.Label} ahora";
        return e.Modes.Length > 0 ? e.Modes[Math.Clamp(mode, 0, e.Modes.Length - 1)] : "";
    }

    /// <summary>Los ajustes, para las ayudas estáticas.</summary>
    private static AppSettings? Settings0;

    private static string PlacementNote(WidgetConfig c) => c.Placement switch
    {
        "top" => " · Siempre encima",
        "normal" => " · Ventana normal",
        _ => "",
    };

    private void FillGroups(StackPanel host)
    {
        host.Children.Clear();
        string q = _search.Trim().ToLowerInvariant();
        foreach (var group in WidgetRegistry.GroupOrder)
        {
            var items = WidgetRegistry.All.Where(e => e.Group == group &&
                (q.Length == 0 || e.Name.ToLowerInvariant().Contains(q) || e.Subtitle.ToLowerInvariant().Contains(q))).ToList();
            if (items.Count == 0) continue;
            int on = items.Count(e => Settings.Widgets.Any(w => w.Id == e.Id && w.On));
            host.Children.Add(Section(group, WidgetRegistry.GroupNotes.GetValueOrDefault(group, ""), $"{items.Count} · {on} activos"));
            var grid = new UniformGrid { Columns = 3 };
            for (int i = 0; i < items.Count; i++)
            {
                var card = GalleryCard(items[i]);
                card.Margin = new Thickness(0, 0, i % 3 == 2 ? 0 : 12, 12);
                grid.Children.Add(card);
            }
            host.Children.Add(grid);
        }

        if (q.Length == 0) host.Children.Add(ExtrasSection());
    }

    private Border GalleryCard(WidgetRegistry.Entry e)
    {
        var cfg = Settings.Widgets.FirstOrDefault(w => w.Id == e.Id);
        bool on = cfg?.On == true;
        var w = e.Create();
        w.Mode = cfg?.Mode ?? 0;

        var stack = new StackPanel();
        var preview = Preview(w, 150, 30);
        stack.Children.Add(new Border { CornerRadius = new CornerRadius(9, 9, 0, 0), ClipToBounds = true, Child = preview });

        var g = new Grid { Margin = new Thickness(14, 12, 14, 12) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var names = new StackPanel();
        names.Children.Add(T(e.Name, 14, "B.Text", FontWeights.SemiBold));
        names.Children.Add(T(on ? $"{ModeName(e, cfg!.Mode)} · En el escritorio" : "No está en el escritorio", 12, "B.Sub", null, new Thickness(0, 2, 0, 0)));
        g.Children.Add(names);
        var sw = Switch(on, v => { _app.SetWidgetOn(e.Id, v); Show("widgets", true); });
        Grid.SetColumn(sw, 1);
        g.Children.Add(sw);
        stack.Children.Add(g);

        var card = new Border
        {
            Background = B("B.Card"),
            BorderBrush = on ? new SolidColorBrush(Color.FromRgb(0x5B, 0x3A, 0x8C)) : B("B.Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Child = stack,
            Cursor = Cursors.Hand,
        };
        card.MouseEnter += (_, _) => card.Background = B("B.CardHover");
        card.MouseLeave += (_, _) => card.Background = B("B.Card");
        card.MouseLeftButtonUp += (_, ev) =>
        {
            if (ev.OriginalSource is DependencyObject d && IsIn(d, sw)) return;
            OpenDetail(e.Id);
        };
        return card;
    }

    private static bool IsIn(DependencyObject d, DependencyObject ancestor)
    {
        for (var x = d; x != null; x = VisualTreeHelper.GetParent(x))
            if (x == ancestor) return true;
        return false;
    }

    /// <summary>Extras: cosas que cambian todos los widgets a la vez (colores y Mood sync).</summary>
    private FrameworkElement ExtrasSection()
    {
        var sp = new StackPanel();
        sp.Children.Add(Section("Extras", "Cambia cómo se ven todos los widgets a la vez"));
        sp.Children.Add(ToggleCard("Mood sync", "Todos los widgets siguen los colores de la portada que suena",
            Settings.MoodSync, v => { Settings.MoodSync = v; _app.RefreshLook(); }));

        sp.Children.Add(Caps("Colores de todos los widgets"));
        var themes = Palette.Themes.Select(t => (t.Id, t.Name, t.Palette)).ToList();
        themes.Add(("custom", "Personalizado", Palette.FromHue(Settings.CustomHue)));
        int sel = Math.Max(0, themes.FindIndex(t => t.Id == Settings.Theme));
        var customSwatch = Swatch(Palette.FromHue(Settings.CustomHue), 22);
        sp.Children.Add(PickGrid(themes, 7, sel, (t, i) =>
        {
            var s = new StackPanel { Margin = new Thickness(8) };
            s.Children.Add(t.Id == "custom" ? customSwatch : Swatch(t.Palette, 22));
            var label = T(t.Name, 11.5, "B.Sub", null, new Thickness(0, 6, 0, 0));
            label.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(label);
            return s;
        }, i =>
        {
            Settings.Theme = themes[i].Id;
            _app.RefreshLook();
        }));
        sp.Children.Add(SliderCard("Color personalizado", 0, 359, Settings.CustomHue, v => $"{v:0}°",
            "Elige un tono: el degradado se abre hacia los dos lados del color.", v =>
            {
                Settings.CustomHue = v;
                customSwatch.Background = new LinearGradientBrush(Palette.FromHue(v).ToGradient(), new Point(0, 0), new Point(1, 0));
                if (Settings.Theme == "custom") _app.RefreshLook();
            }));
        return sp;
    }

    private void OpenDetail(string id)
    {
        _detailId = id;
        Show("widgets");
    }

    // ------------------------------------------------------------------
    //  Detalle de un widget
    // ------------------------------------------------------------------

    private FrameworkElement DetailPage(string id)
    {
        var entry = WidgetRegistry.Find(id);
        if (entry == null)
        {
            _detailId = null;
            return WidgetsPage();
        }
        var cfg = Settings.Widget(id);
        Settings0 = Settings;
        bool env = id == "environments";
        var sample = entry.Create();
        bool screen = entry.Group == "Pantalla completa";
        var page = new StackPanel { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };

        var back = new StackPanel { Orientation = Orientation.Horizontal, Cursor = Cursors.Hand, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 12), HorizontalAlignment = HorizontalAlignment.Left };
        back.Children.Add(Icon("", 11));
        back.Children.Add(T("Widgets", 13, "B.Sub", null, new Thickness(8, 0, 0, 0)));
        back.MouseLeftButtonUp += (_, _) => { _detailId = null; Show("widgets"); };
        page.Children.Add(back);
        page.Children.Add(PageTitle(entry.Name));
        page.Children.Add(Caps(entry.Subtitle.Length > 0 ? entry.Subtitle : entry.Group, new Thickness(0, 18, 0, 6)));
        if (env) page.Children.Add(T("Un mundo entero detrás de tus iconos que lee la música y se arma a su alrededor: una canción acústica tranquila flota, una pesada llueve y la música electrónica se vuelve geometría de neón. Cada canción nueva se lee de nuevo y pasa con un fundido lento, así nunca tienes que cambiar de estilo.", 13.5, "B.Sub", null, new Thickness(0, 0, 0, 16)));
        else page.Children.Add(T(Description(entry), 13.5, "B.Sub", null, new Thickness(0, 0, 0, 16)));

        page.Children.Add(ToggleCard(env ? "Mostrar un entorno en el escritorio" : screen ? "Ponerlo en la pantalla" : "Poner en el escritorio",
            "Arranca con la app desde ahora, hasta que lo apagues", cfg.On, v => { _app.SetWidgetOn(id, v); if (env) Show("widgets", true); }));
        if (!screen)
        {
            page.Children.Add(ToggleCard("Mostrar en pantalla completa",
                "Flota encima del visualizador de pantalla completa, esté o no en el escritorio",
                Settings.Fullscreen.Overlay.Contains(id), v =>
                {
                    Settings.Fullscreen.Overlay.Remove(id);
                    if (v) { Settings.Fullscreen.Overlay.Add(id); Settings.Fullscreen.BringWidgets = true; }
                    _app.Save();
                }));
        }

        // Vista previa grande, al tamaño que tiene en el escritorio.
        double k = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Size design = cfg.Width > 0 && !screen ? new Size(cfg.Width / k, cfg.Height / k) : sample.DefaultSize;
        var big = entry.Create();
        big.Mode = cfg.Mode;
        if (big is EnvironmentWidget bigEnv) bigEnv.Preview = 2;
        var bigView = Preview(big, 280, 60, new SolidColorBrush(Color.FromRgb(0x05, 0x05, 0x08)), design);
        page.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = bigView, Margin = new Thickness(0, 0, 0, env ? 6 : 10), BorderBrush = B("B.Line"), BorderThickness = new Thickness(1) });
        if (env)
        {
            // Qué está haciendo el escritorio ahora, como en Weyv.
            var caption = T("", 12.5, "B.Sub", null, new Thickness(2, 0, 0, 10));
            void Describe()
            {
                var m = EnvironmentWidget.LiveMood;
                if (!cfg.On) caption.Text = "Vista previa: enciéndelo para ponerlo en tu escritorio";
                else if (m == null) caption.Text = cfg.Mode == 0 ? "Esperando música" : "Empezando…";
                else caption.Text = $"{(EnvironmentWidget.LiveAuto ? "Leyendo la música: " : "")}{m.Label} — {m.Hint.ToLowerInvariant()}";
            }
            Describe();
            Action onMood = () => Dispatcher.BeginInvoke(Describe);
            EnvironmentWidget.LiveMoodChanged += onMood;
            caption.Unloaded += (_, _) => EnvironmentWidget.LiveMoodChanged -= onMood;
            page.Children.Add(caption);
        }

        // Estilo: los modos como tarjetas con su propia vista previa.
        if (env)
        {
            page.Children.Add(Caps("Mundo"));
            page.Children.Add(PickGrid(entry.Modes, 4, Math.Clamp(cfg.Mode, 0, entry.Modes.Length - 1), (name, i) =>
            {
                var w = new EnvironmentWidget { Mode = i, Preview = 1 };
                var s = new StackPanel { Margin = new Thickness(10) };
                s.Children.Add(new Border { CornerRadius = new CornerRadius(7), ClipToBounds = true, Child = Preview(w, 92, 24, Brushes.Black, new Size(1920, 1080)) });
                s.Children.Add(T(name, 13, "B.Text", FontWeights.SemiBold, new Thickness(2, 9, 0, 0)));
                s.Children.Add(T(i == 0 ? EnvironmentWidget.AutoHint : EnvironmentWidget.Moods[i - 1].Hint, 11.5, "B.Sub", null, new Thickness(2, 2, 0, 0)));
                return s;
            }, i =>
            {
                cfg.Mode = i;
                big.Mode = i;
                _app.ApplyWidget(id);
            }));

            var ec = Settings.Env ??= new EnvConfig();
            page.Children.Add(Caps("Colores"));
            string[] colorIds = { "mood", "art", "widget" };
            page.Children.Add(Segmented(new[] { "Los del mundo", "Colores de la portada", "Igual que el visualizador" },
                Math.Max(0, Array.IndexOf(colorIds, ec.Colors)), i => { ec.Colors = colorIds[i]; _app.Save(); }));

            page.Children.Add(Caps("Sensación"));
            page.Children.Add(SliderCard("Fuerza", 0.4, 1.8, ec.Intensity, v => $"{v * 100:0} %", "",
                v => { ec.Intensity = Math.Round(v / 0.05) * 0.05; _app.Save(); }));
            page.Children.Add(ToggleCard("Seguir la canción cuando cambia",
                "Cambia cuando una canción claramente cambia de marcha (un puente, un drop), no solo entre canciones",
                ec.Adapt, v => { ec.Adapt = v; _app.Save(); }, new Thickness(0, 10, 0, 0)));
        }
        else if (entry.Modes.Length > 1)
        {
            page.Children.Add(Caps("Estilo"));
            int cols = entry.Modes.Length == 4 ? 4 : entry.Modes.Length == 2 ? 2 : 3;
            page.Children.Add(PickGrid(entry.Modes, cols, Math.Clamp(cfg.Mode, 0, entry.Modes.Length - 1), (name, i) =>
            {
                var w = entry.Create();
                w.Mode = i;
                var s = new StackPanel { Margin = new Thickness(10) };
                s.Children.Add(new Border { CornerRadius = new CornerRadius(7), ClipToBounds = true, Child = Preview(w, 110, 24) });
                s.Children.Add(T(name, 13, "B.Text", FontWeights.SemiBold, new Thickness(2, 9, 0, 0)));
                return s;
            }, i =>
            {
                cfg.Mode = i;
                big.Mode = i;
                _app.ApplyWidget(id);
            }));
        }

        page.Children.Add(Caps(env ? "Pantalla" : "Ajuste fino"));
        page.Children.Add(SliderCard("Opacidad", 0.15, 1, cfg.Opacity, v => v >= 0.995 ? "Sólido" : $"{v * 100:0} %",
            "", v => { cfg.Opacity = v; bigView.Opacity = v; _app.ApplyWidget(id); }));

        if (big is EffectWidget bigFx && bigFx.CanCover)
        {
            bigFx.Cover = cfg.Cover;
            if (cfg.Cover) bigView.DesignSize = new Size(1920, 1080);
            page.Children.Add(ToggleCard("Cubrir toda la pantalla",
                "Ocupa el monitor entero con un cielo propio y tapa tu fondo de pantalla, como un fondo animado",
                cfg.Cover, v =>
                {
                    cfg.Cover = v;
                    bigFx.Cover = v;
                    bigView.DesignSize = v ? new Size(1920, 1080) : (cfg.Width > 0 ? new Size(cfg.Width / k, cfg.Height / k) : sample.DefaultSize);
                    _app.ApplyWidget(id);
                    _app.RestackWidgets();
                }, new Thickness(0, 10, 0, 0)));
        }

        if (!screen)
        {
            page.Children.Add(ToggleCard("Bloquear",
                "Fija su lugar: ya no se mueve con el ratón y los clics lo atraviesan",
                cfg.Locked, v => { cfg.Locked = v; _app.ApplyWidget(id); }, new Thickness(0, 10, 0, 0)));
            page.Children.Add(Caps("Tamaño"));
            var screenB = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
            if (cfg.Width <= 0) { cfg.Width = (int)(sample.DefaultSize.Width * k); cfg.Height = (int)(sample.DefaultSize.Height * k); }
            var sizes = new UniformGrid { Columns = 2 };
            sizes.Children.Add(SliderCard("Ancho", 120, screenB.Width, cfg.Width, v => $"{v:0} px", "", v =>
            {
                cfg.Width = (int)v;
                bigView.DesignSize = new Size(cfg.Width / k, cfg.Height / k);
                _app.ApplyWidget(id);
            }, new Thickness(0, 0, 10, 10)));
            sizes.Children.Add(SliderCard("Alto", 40, screenB.Height, cfg.Height, v => $"{v:0} px", "", v =>
            {
                cfg.Height = (int)v;
                bigView.DesignSize = new Size(cfg.Width / k, cfg.Height / k);
                _app.ApplyWidget(id);
            }));
            page.Children.Add(sizes);
            page.Children.Add(T("O en el escritorio: pasa el ratón por encima, arrástralo desde cualquier parte para moverlo y usa la esquina para cambiar el tamaño. Doble clic abre estos ajustes.", 12, "B.Sub", null, new Thickness(2, 0, 0, 0)));

            page.Children.Add(Caps("Ubicación"));
            string[] places = { "desktop", "top", "normal" };
            page.Children.Add(Segmented(new[] { "En el escritorio", "Siempre encima", "Ventana normal" },
                Math.Max(0, Array.IndexOf(places, cfg.Placement)), i =>
                {
                    cfg.Placement = places[i];
                    _app.ApplyWidget(id);
                }));
            page.Children.Add(T("En el escritorio queda detrás de todas tus ventanas. Los clics pasan a través del widget, salvo en sus botones.",
                12, "B.Sub", null, new Thickness(2, 8, 0, 0)));
        }

        var actions = new WrapPanel { Margin = new Thickness(0, 22, 0, 0) };
        if (!screen)
        {
            var reset = Button("Restablecer posición", () => { _app.ResetWidgetPosition(id); Show("widgets", true); });
            reset.Margin = new Thickness(0, 0, 10, 0);
            actions.Children.Add(reset);
        }
        actions.Children.Add(Button("Restablecer estilo", () =>
        {
            cfg.Mode = 0;
            cfg.Opacity = 1;
            cfg.Placement = "desktop";
            _app.ApplyWidget(id);
            Show("widgets", true);
        }));
        page.Children.Add(actions);
        return page;
    }

    private static string Description(WidgetRegistry.Entry e) => e.Group switch
    {
        "Visualizadores" => "Se mueve con lo que suene en tu PC: Spotify, una pestaña del navegador, un juego o cualquier otra cosa. Elige un estilo, la opacidad y el tamaño; los colores salen de Extras o de la portada con Mood sync.",
        "Objetos musicales" => "Un objeto que acompaña la canción: usa la portada y el título de lo que Windows muestra en sus controles multimedia.",
        "Pantalla completa" => "Cubre el monitor entero, detrás de tus iconos y ventanas. Se pausa sola cuando un programa maximizado lo tapa.",
        _ => "Información en el escritorio que se actualiza sola. Usa los colores de los demás widgets.",
    };
}
