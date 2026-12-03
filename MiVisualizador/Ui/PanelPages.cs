using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MiVisualizador.Effects;
using MiVisualizador.Ui;
using MiVisualizador.Widgets;
using static MiVisualizador.Ui.U;

namespace MiVisualizador;

internal sealed partial class PanelWindow
{
    // ------------------------------------------------------------------
    //  Audio
    // ------------------------------------------------------------------

    private FrameworkElement AudioPage()
    {
        var a = Settings.Audio;
        var devices = AudioCapture.ListDevices();
        string current = a.DeviceId.Length == 0 ? "Automático" : devices.FirstOrDefault(d => d.Id == a.DeviceId)?.Name ?? "Automático";

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });

        var left = new StackPanel();
        left.Children.Add(PageHeader("Audio", "Escuchando: " + current));

        // Escuchando ahora, con el medidor de nivel.
        var meter = new WidgetView(Engine, new LevelMeter(a.DeviceId.Length == 0 ? "Audio del sistema" : current, Engine)) { Height = 60, MaxFps = 30 };
        var listening = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        head.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = B("B.Accent"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        head.Children.Add(Caps("Escuchando ahora", new Thickness(0)));
        listening.Children.Add(head);
        listening.Children.Add(meter);
        var lc = Card(listening);
        lc.Background = new LinearGradientBrush(Color.FromRgb(0x1C, 0x15, 0x2A), Color.FromRgb(0x15, 0x15, 0x1A), 90);
        left.Children.Add(lc);

        // Qué escuchar.
        left.Children.Add(Section("Escuchar", "Lo que esté sonando: Spotify, una pestaña del navegador, un juego", "", new Thickness(0, 18, 0, 12)));
        var options = new List<(string Id, string Title, string Sub)>
        {
            ("", "Automático", "Recomendado. Lo que suena en tus altavoces o auriculares, y nunca un micrófono."),
        };
        foreach (var d in devices.Where(d => d.IsOutput))
            options.Add((d.Id, d.Name, "Solo lo que suena por esta salida, aunque no sea la predeterminada."));
        var mics = devices.Where(d => !d.IsOutput).ToList();
        int micStart = options.Count;
        foreach (var d in mics)
            options.Add((d.Id, d.Name, "Entrada: reacciona al sonido de la habitación o a Stereo Mix."));
        int sel = Math.Max(0, options.FindIndex(o => o.Id == a.DeviceId));

        string group = "audiosrc";
        var outList = new StackPanel();
        var micList = new StackPanel();
        for (int i = 0; i < options.Count; i++)
        {
            var o = options[i];
            var content = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
            content.Children.Add(T(o.Title, 13.5, "B.Text", FontWeights.SemiBold));
            content.Children.Add(T(o.Sub, 12, "B.Sub", null, new Thickness(0, 2, 0, 0)));
            var rb = new RadioButton { Style = S("PickCard"), GroupName = group, IsChecked = i == sel, Content = content, Margin = new Thickness(0, 0, 0, 8) };
            string id = o.Id;
            rb.Checked += (_, _) => { a.DeviceId = id; _app.ApplyAudio(); };
            (i >= micStart ? micList : outList).Children.Add(rb);
        }
        left.Children.Add(outList);
        if (mics.Count > 0)
        {
            var exp = new Expander
            {
                Header = T($"O un micrófono, para reaccionar a la habitación  ({mics.Count})", 13, "B.Sub", FontWeights.SemiBold),
                Content = micList,
                IsExpanded = sel >= micStart,
                Foreground = B("B.Sub"),
                Margin = new Thickness(0, 4, 0, 0),
            };
            left.Children.Add(exp);
        }

        // Respuesta.
        left.Children.Add(Section("Respuesta", "Lo fuerte que reaccionan los widgets", "", new Thickness(0, 22, 0, 12)));
        var resp = new UniformGrid { Columns = 2 };
        resp.Children.Add(SliderCard("Sensibilidad", 0, 1, a.Sensitivity, v => $"{0.5 + v * 1.5:0.00}×",
            "Súbela si la fuente suena bajito; bájala si todo llega arriba.", v => { a.Sensitivity = v; _app.ApplyAudio(); }, new Thickness(0, 0, 10, 10)));
        resp.Children.Add(SliderCard("Suavizado", 0, 1, a.Smoothing, v => $"{v:0.00}",
            "Bajo es nervioso y preciso; alto es fluido y tranquilo.", v => { a.Smoothing = v; _app.ApplyAudio(); }));
        left.Children.Add(resp);
        left.Children.Add(SliderCard("Golpes de bajo", 0, 1, a.BeatSensitivity, v => v < 0.33 ? "Pocos" : v < 0.66 ? "Normal" : "Muchos",
            "Cuántos golpes detecta: mueven las partículas, las ondas y los destellos.", v => { a.BeatSensitivity = v; _app.ApplyAudio(); }));

        grid.Children.Add(left);

        // Derecha: vista previa con el primer visualizador y sus datos.
        var right = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        var first = Settings.Widgets.Where(w => w.On).OrderByDescending(w => w.Order)
            .Select(w => (Cfg: w, Entry: WidgetRegistry.Find(w.Id))).FirstOrDefault(x => x.Entry?.Group == "Visualizadores");
        var entry = first.Entry ?? WidgetRegistry.Find("bars")!;
        var pw = entry.Create();
        pw.Mode = first.Cfg?.Mode ?? 0;
        var preview = Preview(pw, 200, 30);
        var song = new WidgetView(Engine, new NowPlayingMini()) { Height = 46, Margin = new Thickness(16, 0, 16, 14) };
        var pv = new Grid();
        pv.RowDefinitions.Add(new RowDefinition());
        pv.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pv.Background = B("B.Preview");
        pv.Children.Add(preview);
        Grid.SetRow(song, 1);
        pv.Children.Add(song);
        right.Children.Add(new Border { CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = pv, BorderBrush = B("B.Line"), BorderThickness = new Thickness(1), Height = 280 });
        var props = new StackPanel();
        var cfg0 = first.Cfg;
        props.Children.Add(PropRow("Estilo", entry.Name + (cfg0 != null && entry.Modes.Length > 1 ? " · " + entry.Modes[Math.Clamp(cfg0.Mode, 0, entry.Modes.Length - 1)] : "")));
        props.Children.Add(PropRow("Tema", Settings.MoodSync ? "Portada (Mood sync)" : Settings.Theme == "custom" ? "Personalizado" : Palette.Themes.FirstOrDefault(t => t.Id == Settings.Theme)?.Name ?? "Aurora"));
        props.Children.Add(PropRow("Ubicación", cfg0 == null ? "—" : cfg0.Placement == "top" ? "Siempre encima" : cfg0.Placement == "normal" ? "Ventana normal" : "En el escritorio"));
        props.Children.Add(PropRow("Tamaño", cfg0 == null || cfg0.Width == 0 ? "—" : $"{cfg0.Width} × {cfg0.Height}", true));
        right.Children.Add(Card(props, new Thickness(0), new Thickness(0, 12, 0, 0)));
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        return grid;
    }

    // ------------------------------------------------------------------
    //  Pantalla completa
    // ------------------------------------------------------------------

    private FrameworkElement FullscreenPage()
    {
        var f = Settings.Fullscreen;
        var page = new StackPanel();
        page.Children.Add(PageHeader("Pantalla completa", "La portada, el visualizador y los controles, en toda la pantalla"));

        // Vista en vivo y teclas.
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition());
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
        var scene = new FullscreenScene(Engine, f);
        var live = Preview(scene, 300, 45, Brushes.Black, new Size(1600, 900));
        var liveBox = new Grid();
        liveBox.Children.Add(new Border { CornerRadius = new CornerRadius(8), ClipToBounds = true, Child = live });
        var tag = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x10, 0x10, 0x14)),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 3, 10, 4),
            Margin = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        var tagSp = new StackPanel { Orientation = Orientation.Horizontal };
        tagSp.Children.Add(new System.Windows.Shapes.Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x5E)), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
        tagSp.Children.Add(T("Vista en vivo", 11.5, "B.Text", FontWeights.SemiBold));
        tag.Child = tagSp;
        liveBox.Children.Add(tag);
        top.Children.Add(liveBox);

        var side = new StackPanel { Margin = new Thickness(16, 0, 0, 0) };
        var go = Button(_app.IsFullscreenOpen ? "Cerrar pantalla completa" : "Abrir pantalla completa", () => _app.ToggleFullscreen(), true, "");
        go.Padding = new Thickness(14, 12, 14, 12);
        side.Children.Add(go);
        side.Children.Add(T("Deja el ratón quieto y los botones de reproducir, pausar y saltar desaparecen.", 12, "B.Sub", null, new Thickness(0, 10, 0, 14)));
        side.Children.Add(new Border { Height = 1, Background = B("B.Line"), Margin = new Thickness(0, 0, 0, 8) });
        side.Children.Add(KeyRow("Abrir desde cualquier sitio", "Ctrl", "Alt", "F"));
        side.Children.Add(KeyRow("Reproducir o pausar", "Espacio"));
        side.Children.Add(KeyRow("Canción anterior o siguiente", "←", "→"));
        side.Children.Add(KeyRow("Cambiar de modo", "A"));
        side.Children.Add(KeyRow("Siguiente visualizador", "V"));
        side.Children.Add(KeyRow("Siguiente color", "C"));
        side.Children.Add(KeyRow("Salir", "Esc"));
        Grid.SetColumn(side, 1);
        top.Children.Add(side);
        var topCard = Card(top, new Thickness(12));
        topCard.Background = new LinearGradientBrush(Color.FromRgb(0x16, 0x16, 0x1B), Color.FromRgb(0x1D, 0x15, 0x2B), 0);
        page.Children.Add(topCard);

        // Modo y fondo, cada opción con su propia vista previa.
        var two = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        two.ColumnDefinitions.Add(new ColumnDefinition());
        two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        two.ColumnDefinitions.Add(new ColumnDefinition());
        var modeCol = new StackPanel();
        modeCol.Children.Add(Section("Modo", "", "", new Thickness(0, 10, 0, 12)));
        string[] layouts = { "visualizer", "cover" };
        modeCol.Children.Add(PickGrid(new[] { "Visualizador", "Portada" }, 2, Math.Max(0, Array.IndexOf(layouts, f.Layout)),
            (name, i) => SceneOption(name, c => c.Layout = layouts[i]), i => { f.Layout = layouts[i]; _app.Save(); }));
        two.Children.Add(modeCol);
        var bgCol = new StackPanel();
        bgCol.Children.Add(Section("Fondo", "", "", new Thickness(0, 10, 0, 12)));
        string[] bgs = { "cover", "blackhole" };
        bgCol.Children.Add(PickGrid(new[] { "Portada difuminada", "Agujero negro" }, 2, Math.Max(0, Array.IndexOf(bgs, f.Background)),
            (name, i) => SceneOption(name, c => c.Background = bgs[i]), i => { f.Background = bgs[i]; _app.Save(); }));
        Grid.SetColumn(bgCol, 2);
        two.Children.Add(bgCol);
        page.Children.Add(two);

        // Visualizador.
        page.Children.Add(Section("Visualizador", "Se usa en el modo Visualizador"));
        var names = FullscreenScene.Styles.Select((s, i) => i == 0 ? FullscreenScene.StyleLabel(Engine, scene, 0) : s.Name).ToList();
        page.Children.Add(Segmented(names, Math.Clamp(f.Style, 0, names.Count - 1), i => { f.Style = i; _app.Save(); }));

        // Color.
        page.Children.Add(Section("Color", "Los colores de la portada siguen a lo que suene"));
        var colors = new List<(string Id, string Name, Palette P)> { ("cover", "Portada", Engine.PaletteFor("cover")) };
        colors.AddRange(Palette.Themes.Select(t => (t.Id, t.Name, t.Palette)));
        page.Children.Add(PickGrid(colors, 7, Math.Max(0, colors.FindIndex(c => c.Id == f.Colors)), (c, i) =>
        {
            var s = new StackPanel { Margin = new Thickness(8) };
            s.Children.Add(Swatch(c.P, 24));
            var l = T(c.Name, 11.5, "B.Sub", null, new Thickness(0, 6, 0, 0));
            l.HorizontalAlignment = HorizontalAlignment.Center;
            s.Children.Add(l);
            return s;
        }, i => { f.Colors = colors[i].Id; _app.Save(); }));

        // Extras.
        page.Children.Add(Section("Extras"));
        var extras = new UniformGrid { Columns = 2 };
        extras.Children.Add(ToggleCard("Ondas con los bajos", "Un anillo suave sale de la portada con cada golpe", f.Ripples,
            v => { f.Ripples = v; _app.Save(); }, new Thickness(0, 0, 10, 10)));
        var screens = System.Windows.Forms.Screen.AllScreens;
        if (screens.Length > 1)
        {
            var mon = new StackPanel();
            mon.Children.Add(T("Pantalla", 13.5, "B.Text", FontWeights.SemiBold, new Thickness(0, 0, 0, 8)));
            mon.Children.Add(Segmented(screens.Select((s, i) => $"{i + 1}{(s.Primary ? " (principal)" : "")}").ToList(),
                Math.Clamp(f.Monitor, 0, screens.Length - 1), i => { f.Monitor = i; _app.Save(); }));
            extras.Children.Add(Card(mon, new Thickness(16, 12, 16, 12)));
        }
        page.Children.Add(extras);

        // Widgets encima.
        page.Children.Add(Section("Widgets encima", "Flotan sobre la pantalla completa"));
        page.Children.Add(ToggleCard("Traer mis widgets", "Los que marques aparecen encima, en el mismo lugar que en tu escritorio",
            f.BringWidgets, v => { f.BringWidgets = v; _app.Save(); }));
        var checks = new UniformGrid { Columns = 5, Margin = new Thickness(4, 6, 0, 0) };
        foreach (var e in WidgetRegistry.All.Where(e => e.Group != "Pantalla completa"))
        {
            string id = e.Id;
            var cb = new CheckBox { Style = S("Check"), Content = e.Name, IsChecked = f.Overlay.Contains(id), Margin = new Thickness(0, 0, 0, 10) };
            cb.Checked += (_, _) => { if (!f.Overlay.Contains(id)) f.Overlay.Add(id); _app.Save(); };
            cb.Unchecked += (_, _) => { f.Overlay.Remove(id); _app.Save(); };
            checks.Children.Add(cb);
        }
        page.Children.Add(checks);
        return page;
    }

    /// <summary>Una tarjeta con la escena de pantalla completa cambiada en un detalle.</summary>
    private FrameworkElement SceneOption(string name, Action<FullscreenConfig> tweak)
    {
        var cfg = Settings.Fullscreen.Clone();
        tweak(cfg);
        var s = new StackPanel { Margin = new Thickness(8) };
        s.Children.Add(new Border { CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = Preview(new FullscreenScene(Engine, cfg), 105, 20, Brushes.Black, new Size(1600, 900)) });
        s.Children.Add(T(name, 12.5, "B.Text", FontWeights.SemiBold, new Thickness(2, 8, 0, 0)));
        return s;
    }

    // ------------------------------------------------------------------
    //  Perfiles
    // ------------------------------------------------------------------

    private FrameworkElement ProfilesPage()
    {
        var page = new StackPanel();
        page.Children.Add(PageHeader("Perfiles", "Guarda tu escritorio y cámbialo cuando quieras"));

        // Guardar el escritorio actual.
        var save = new Grid();
        save.ColumnDefinitions.Add(new ColumnDefinition());
        save.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
        left.Children.Add(T("Guarda tu escritorio como perfil", 15, "B.Text", FontWeights.SemiBold));
        left.Children.Add(T("Todos los widgets con su sitio y su estilo, los colores, el audio y la pantalla completa.", 12.5, "B.Sub", null, new Thickness(0, 4, 0, 14)));
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = Field("", "Ponle nombre, como Trabajo o Juegos");
        row.Children.Add(name);
        var saveBtn = Button("Guardar perfil", () =>
        {
            if (name.Text.Trim().Length == 0) { name.Focus(); return; }
            _app.SaveProfile(name.Text);
            Show("profiles");
        }, true);
        saveBtn.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(saveBtn, 1);
        row.Children.Add(saveBtn);
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) saveBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
        left.Children.Add(row);
        save.Children.Add(left);
        var mapCol = new StackPanel();
        mapCol.Children.Add(new DesktopMap(Settings.Widgets) { Height = 130 });
        int n = Settings.Widgets.Count(w => w.On);
        var cap = T($"Tu escritorio ahora · {n} widgets", 11.5, "B.Sub", null, new Thickness(0, 6, 0, 0));
        cap.HorizontalAlignment = HorizontalAlignment.Center;
        mapCol.Children.Add(cap);
        Grid.SetColumn(mapCol, 1);
        save.Children.Add(mapCol);
        page.Children.Add(Card(save, new Thickness(20)));

        // Tus perfiles.
        page.Children.Add(Section("Tus perfiles", "", Settings.Profiles.Count.ToString()));
        if (Settings.Profiles.Count == 0)
            page.Children.Add(T("Todavía no guardaste ninguno. Arma tu escritorio y guárdalo arriba.", 13, "B.Sub", null, new Thickness(2, 0, 0, 10)));
        foreach (var p in Settings.Profiles.ToList())
            page.Children.Add(ProfileCard(p));

        page.Children.Add(ToggleCard("Cambiar de perfil solo", "A la hora elegida, o mientras el programa indicado esté abierto",
            Settings.System.AutoProfiles, v => { Settings.System.AutoProfiles = v; _app.Save(); }, new Thickness(0, 6, 0, 0)));

        // Compartir.
        page.Children.Add(Section("Compartir con amigos"));
        var share = new UniformGrid { Columns = 2 };
        var send = new StackPanel();
        send.Children.Add(T("Enviar el tuyo", 14, "B.Text", FontWeights.SemiBold));
        send.Children.Add(T("Un código con tu escritorio actual; tu amigo lo pega en su MiVisualizador.", 12, "B.Sub", null, new Thickness(0, 3, 0, 12)));
        var shareName = Field(Settings.ActiveProfile, "Nombre para compartir");
        send.Children.Add(shareName);
        var sendBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var copied = T("", 12, "B.Accent", null, new Thickness(10, 0, 0, 0));
        var copyBtn = Button("Copiar código", () =>
        {
            var prof = Settings.ToProfile(shareName.Text.Trim().Length > 0 ? shareName.Text.Trim() : "Mi escritorio");
            try { Clipboard.SetText(AppSettings.ExportCode(prof)); copied.Text = "Copiado"; } catch { copied.Text = "No se pudo copiar"; }
        }, false, "");
        sendBtns.Children.Add(copyBtn);
        var fileBtn = Button("Guardar como archivo", () =>
        {
            var prof = Settings.ToProfile(shareName.Text.Trim().Length > 0 ? shareName.Text.Trim() : "Mi escritorio");
            var dlg = new Microsoft.Win32.SaveFileDialog { FileName = prof.Name + ".mivis", Filter = "Perfil de MiVisualizador|*.mivis" };
            if (dlg.ShowDialog(this) == true)
            {
                try { File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(prof)); copied.Text = "Guardado"; } catch { copied.Text = "No se pudo guardar"; }
            }
        }, false, "");
        fileBtn.Margin = new Thickness(8, 0, 0, 0);
        sendBtns.Children.Add(fileBtn);
        sendBtns.Children.Add(copied);
        send.Children.Add(sendBtns);
        share.Children.Add(Card(send, null, new Thickness(0, 0, 10, 10)));

        var use = new StackPanel();
        use.Children.Add(T("Usar el de un amigo", 14, "B.Text", FontWeights.SemiBold));
        use.Children.Add(T("Pega su código o abre su archivo: se guarda como un perfil nuevo.", 12, "B.Sub", null, new Thickness(0, 3, 0, 12)));
        var code = Field("", "Pega el código aquí");
        use.Children.Add(code);
        var useBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var status = T("", 12, "B.Accent", null, new Thickness(10, 0, 0, 0));
        void Import(string text)
        {
            var p = AppSettings.ImportCode(text);
            if (p == null) { status.Text = "Ese código no sirve"; return; }
            string baseName = p.Name.Length > 0 ? p.Name : "De un amigo";
            string final = baseName;
            for (int i = 2; Settings.Profiles.Any(x => x.Name == final); i++) final = $"{baseName} ({i})";
            p.Name = final;
            Settings.Profiles.Add(p);
            _app.RefreshTrayProfiles();
            _app.Save();
            Show("profiles");
        }
        useBtns.Children.Add(Button("Pegar", () =>
        {
            try { code.Text = Clipboard.GetText(); } catch { }
            if (code.Text.Trim().Length > 0) Import(code.Text);
        }, false, ""));
        var openBtn = Button("Abrir archivo", () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Perfil de MiVisualizador|*.mivis;*.json|Todos|*.*" };
            if (dlg.ShowDialog(this) == true)
            {
                try { Import(File.ReadAllText(dlg.FileName)); } catch { status.Text = "No se pudo abrir"; }
            }
        }, false, "");
        openBtn.Margin = new Thickness(8, 0, 0, 0);
        useBtns.Children.Add(openBtn);
        useBtns.Children.Add(status);
        use.Children.Add(useBtns);
        share.Children.Add(Card(use));
        page.Children.Add(share);
        return page;
    }

    private Border ProfileCard(Profile p)
    {
        bool active = Settings.ActiveProfile == p.Name;
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(new DesktopMap(p.Widgets) { Height = 76, VerticalAlignment = VerticalAlignment.Top });

        var body = new StackPanel { Margin = new Thickness(18, 0, 0, 0) };
        var head = new Grid();
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal };
        if (active)
        {
            var tag = Pill("Activo", "B.Accent");
            tag.BorderBrush = B("B.Accent");
            tag.Margin = new Thickness(0, 0, 10, 0);
            nameRow.Children.Add(tag);
        }
        nameRow.Children.Add(T(p.Name, 15, "B.Text", FontWeights.SemiBold));
        nameRow.Children.Add(T($"   {p.Widgets.Count(w => w.On)} widgets", 12, "B.Sub"));
        head.Children.Add(nameRow);
        var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        icons.Children.Add(IconButton("", "Copiar código para compartir", () => { try { Clipboard.SetText(AppSettings.ExportCode(p)); } catch { } }, 13));
        icons.Children.Add(IconButton("", "Borrar", () => { _app.DeleteProfile(p.Name); Show("profiles"); }, 13));
        head.Children.Add(icons);
        body.Children.Add(head);

        var auto = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        auto.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        auto.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        auto.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        auto.ColumnDefinitions.Add(new ColumnDefinition());
        auto.Children.Add(T("Se activa a las", 12.5, "B.Sub", null, new Thickness(0, 0, 10, 0)));
        var time = Field(p.AutoTime, "18:00");
        time.TextChanged += (_, _) =>
        {
            string t = time.Text.Trim();
            p.AutoTime = TimeSpan.TryParse(t, out var ts) && t.Contains(':') ? ts.ToString(@"hh\:mm") : "";
            _app.Save();
        };
        Grid.SetColumn(time, 1);
        auto.Children.Add(time);
        var orApp = T("o mientras esté abierto", 12.5, "B.Sub", null, new Thickness(16, 0, 10, 0));
        Grid.SetColumn(orApp, 2);
        auto.Children.Add(orApp);
        var app = Field(p.AutoApp, "Spotify.exe");
        app.TextChanged += (_, _) => { p.AutoApp = app.Text.Trim(); _app.Save(); };
        Grid.SetColumn(app, 3);
        auto.Children.Add(app);
        body.Children.Add(auto);

        var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        btns.Children.Add(Button(active ? "Aplicar de nuevo" : "Aplicar", () => { _app.ApplyProfile(p.Name); Show("profiles"); }, true));
        var upd = Button("Actualizar desde el escritorio", () => { _app.SaveProfile(p.Name); Show("profiles"); });
        upd.Margin = new Thickness(8, 0, 0, 0);
        btns.Children.Add(upd);
        body.Children.Add(btns);
        Grid.SetColumn(body, 1);
        g.Children.Add(body);

        var card = Card(g, new Thickness(16));
        if (active) card.BorderBrush = new SolidColorBrush(Color.FromRgb(0x5B, 0x3A, 0x8C));
        return card;
    }

    // ------------------------------------------------------------------
    //  Sistema
    // ------------------------------------------------------------------

    private FrameworkElement SystemPage()
    {
        var s = Settings.System;
        var page = new StackPanel { MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(PageHeader("Sistema", ""));

        page.Children.Add(Section("Inicio", "", "", new Thickness(0, 0, 0, 12)));
        page.Children.Add(ToggleCard("Abrir al iniciar sesión", "Tus widgets aparecen solos al encender el PC",
            StartupLauncher.IsEnabled(), v => { s.StartWithWindows = v; StartupLauncher.Set(v); _app.Save(); }));

        page.Children.Add(Section("Rendimiento", "Los widgets bajan a 20 fps cuando no suena nada"));
        int[] fps = { 24, 30, 60, 240 };
        page.Children.Add(Segmented(new[] { "24", "30", "60 fps", "Sin límite" }, Math.Max(0, Array.IndexOf(fps, s.MaxFps)),
            i => { s.MaxFps = fps[i]; _app.Save(); }));
        page.Children.Add(new Border { Height = 12 });
        page.Children.Add(ToggleCard("Pausar cuando algo los tapa", "Si una ventana maximizada o un juego cubre la pantalla, los widgets dejan de dibujar",
            s.PauseWhenCovered, v => { s.PauseWhenCovered = v; _app.Save(); }));
        page.Children.Add(ToggleCard("Ahorro en silencio", "Sin música, todo baja a 20 fps",
            s.SaveWhenSilent, v => { s.SaveWhenSilent = v; _app.Save(); }));

        page.Children.Add(Section("Atajos"));
        var keys = new StackPanel();
        keys.Children.Add(KeyRow("Ocultar o mostrar los widgets", "Ctrl", "Alt", "M"));
        keys.Children.Add(KeyRow("Pantalla completa", "Ctrl", "Alt", "F"));
        keys.Children.Add(KeyRow("Abrir este panel", "Clic en el icono de la bandeja"));
        keys.Children.Add(KeyRow("Terminar de mover widgets", "Enter"));
        page.Children.Add(Card(keys));

        page.Children.Add(Section("Acerca de"));
        var about = new Grid();
        about.ColumnDefinitions.Add(new ColumnDefinition());
        about.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var info = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        info.Children.Add(T("MiVisualizador 2.0", 14, "B.Text", FontWeights.SemiBold));
        info.Children.Add(T("Escucha lo que suena en tu PC solo para dibujarlo: no graba nada ni lo envía a ningún sitio.", 12, "B.Sub", null, new Thickness(0, 3, 0, 0)));
        about.Children.Add(info);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        btns.Children.Add(Button("Carpeta de ajustes", () =>
        {
            try { Directory.CreateDirectory(AppSettings.FolderPath); Process.Start(new ProcessStartInfo("explorer.exe", AppSettings.FolderPath)); } catch { }
        }, false, ""));
        var quit = Button("Salir", () => _app.Quit(), false, "");
        quit.Margin = new Thickness(8, 0, 0, 0);
        btns.Children.Add(quit);
        Grid.SetColumn(btns, 1);
        about.Children.Add(btns);
        page.Children.Add(Card(about));
        return page;
    }
}

/// <summary>Medidor de nivel "bajo → alto" con el nombre del dispositivo.</summary>
internal sealed class LevelMeter : DesktopWidget
{
    private readonly string _device;
    private readonly VisualEngine _engine;
    private double _level, _peak;

    public LevelMeter(string device, VisualEngine engine)
    {
        _device = device;
        _engine = engine;
    }

    public override string Id => "_meter";
    public override string Name => "";
    public override string Group => "";

    public override void Update(VisualContext c)
    {
        double v = Math.Clamp(Math.Sqrt(Math.Max(c.Audio.LevelL, c.Audio.LevelR)) * 1.6, 0, 1);
        _level += (v - _level) * (1 - Math.Exp(-c.Dt * (v > _level ? 25 : 6)));
        _peak = Math.Max(_level, _peak - c.Dt * 0.4);
    }

    public override void Render(DrawingContext dc, VisualContext c, Rect b)
    {
        var name = Paint.Text(_device, 13.5, Paint.Brush(Colors.White), c.PixelsPerDip, FontWeights.SemiBold, maxWidth: b.Width - 90);
        dc.DrawText(name, new Point(b.X, b.Y));
        var rate = Paint.Text($"{_engine.Audio.SampleRate / 1000.0:0.0} kHz", 12, Paint.Brush(Color.FromRgb(0x8E, 0x8C, 0x99)), c.PixelsPerDip);
        dc.DrawText(rate, new Point(b.Right - rate.Width, b.Y + 1));
        double y = b.Y + 26;
        var track = new Rect(b.X, y, b.Width, 7);
        dc.DrawRoundedRectangle(Paint.Brush(Color.FromRgb(0x2E, 0x2E, 0x36)), null, track, 3.5, 3.5);
        var fill = new LinearGradientBrush(Color.FromRgb(0xA8, 0x55, 0xF7), Color.FromRgb(0xF0, 0x80, 0xFF), 0);
        fill.Freeze();
        dc.DrawRoundedRectangle(fill, null, new Rect(b.X, y, Math.Max(7, b.Width * _level), 7), 3.5, 3.5);
        dc.DrawRectangle(Paint.Brush(Colors.White, 0.7), null, new Rect(b.X + b.Width * _peak - 1, y - 1, 2, 9));
        var sub = Paint.Brush(Color.FromRgb(0x8E, 0x8C, 0x99));
        dc.DrawText(Paint.Text("bajo", 11, sub, c.PixelsPerDip), new Point(b.X, y + 12));
        var loud = Paint.Text("alto", 11, sub, c.PixelsPerDip);
        dc.DrawText(loud, new Point(b.Right - loud.Width, y + 12));
    }
}

/// <summary>Mapa en miniatura del escritorio con un rectángulo de color por widget.</summary>
internal sealed class DesktopMap : FrameworkElement
{
    private readonly List<WidgetConfig> _widgets;

    public DesktopMap(IEnumerable<WidgetConfig> widgets) => _widgets = widgets.Where(w => w.On).OrderBy(w => w.Order).ToList();

    protected override void OnRender(DrawingContext dc)
    {
        var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        double w = ActualWidth, h = ActualHeight;
        double k = Math.Min(w / screen.Width, h / screen.Height);
        var r = new Rect((w - screen.Width * k) / 2, (h - screen.Height * k) / 2, screen.Width * k, screen.Height * k);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x24, 0x1A, 0x3A), Color.FromRgb(0x10, 0x1E, 0x2C), 45),
            new Pen(new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x3C)), 1), r, 6, 6);
        int i = 0;
        foreach (var cfg in _widgets)
        {
            var col = Palette.Aurora.Sample(_widgets.Count <= 1 ? 0.3 : (double)i++ / (_widgets.Count - 1));
            Rect wr;
            if (cfg.Width <= 0 || WidgetRegistry.Find(cfg.Id)?.Group == "Pantalla completa")
                wr = cfg.Width <= 0 && WidgetRegistry.Find(cfg.Id)?.Group != "Pantalla completa"
                    ? new Rect(r.X + r.Width * 0.4, r.Y + r.Height * 0.4, r.Width * 0.2, r.Height * 0.15)
                    : new Rect(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            else
                wr = new Rect(r.X + (cfg.X - screen.X) * k, r.Y + (cfg.Y - screen.Y) * k, Math.Max(4, cfg.Width * k), Math.Max(3, cfg.Height * k));
            wr.Intersect(r);
            if (wr.IsEmpty) continue;
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x55, col.R, col.G, col.B)),
                new Pen(new SolidColorBrush(col), 1), wr, 2, 2);
        }
    }
}
