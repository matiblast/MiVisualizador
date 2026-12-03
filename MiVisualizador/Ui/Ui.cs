using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Ui;

/// <summary>Piezas reutilizables del panel, con el estilo de Theme.xaml.</summary>
internal static class U
{
    private static int _group;

    public static Brush B(string key) => (Brush)System.Windows.Application.Current.FindResource(key);
    public static Style S(string key) => (Style)System.Windows.Application.Current.FindResource(key);
    public static FontFamily Icons => (FontFamily)System.Windows.Application.Current.FindResource("F.Icon");
    public static FontFamily Head => (FontFamily)System.Windows.Application.Current.FindResource("F.Head");

    public static TextBlock T(string text, double size = 13, string brush = "B.Text", FontWeight? weight = null, Thickness? margin = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = B(brush),
        FontWeight = weight ?? FontWeights.Normal,
        Margin = margin ?? new Thickness(0),
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Icon(string glyph, double size = 14, string brush = "B.Sub") => new()
    {
        Text = glyph,
        FontFamily = Icons,
        FontSize = size,
        Foreground = B(brush),
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock PageTitle(string text) => new()
    {
        Text = text,
        FontFamily = Head,
        FontSize = 28,
        FontWeight = FontWeights.SemiBold,
        Foreground = B("B.Text"),
    };

    /// <summary>Título grande de la página con una nota gris a la derecha.</summary>
    public static Grid PageHeader(string title, string right)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 20) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(PageTitle(title));
        var r = T(right, 12.5, "B.Sub");
        r.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(r, 1);
        g.Children.Add(r);
        return g;
    }

    public static TextBlock Caps(string text, Thickness? margin = null) => new()
    {
        Text = text.ToUpperInvariant(),
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = B("B.Sub"),
        Margin = margin ?? new Thickness(0, 22, 0, 10),
    };

    public static Border Card(UIElement child, Thickness? padding = null, Thickness? margin = null) => new()
    {
        Background = B("B.Card"),
        BorderBrush = B("B.Line"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = padding ?? new Thickness(16),
        Margin = margin ?? new Thickness(0, 0, 0, 10),
        Child = child,
    };

    /// <summary>"Título  nota gris ──────── contador".</summary>
    public static Grid Section(string title, string note = "", string right = "", Thickness? margin = null)
    {
        var g = new Grid { Margin = margin ?? new Thickness(0, 26, 0, 12) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(T(title, 15.5, "B.Text", FontWeights.SemiBold));
        var n = T(note, 12, "B.Sub", null, new Thickness(10, 2, 0, 0));
        Grid.SetColumn(n, 1);
        g.Children.Add(n);
        var line = new Border { Height = 1, Background = B("B.Line"), Margin = new Thickness(12, 2, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(line, 2);
        g.Children.Add(line);
        var r = T(right, 11.5, "B.Dim");
        Grid.SetColumn(r, 3);
        g.Children.Add(r);
        return g;
    }

    public static CheckBox Switch(bool on, Action<bool> changed)
    {
        var cb = new CheckBox { Style = S("Switch"), IsChecked = on };
        cb.Checked += (_, _) => changed(true);
        cb.Unchecked += (_, _) => changed(false);
        return cb;
    }

    /// <summary>Interruptor a la izquierda con título y explicación, dentro de una tarjeta.</summary>
    public static Border ToggleCard(string title, string sub, bool on, Action<bool> changed, Thickness? margin = null)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var sw = Switch(on, changed);
        sw.Margin = new Thickness(0, 0, 14, 0);
        g.Children.Add(sw);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(T(title, 13.5, "B.Text", FontWeights.SemiBold));
        if (sub.Length > 0) texts.Children.Add(T(sub, 12, "B.Sub", null, new Thickness(0, 2, 0, 0)));
        Grid.SetColumn(texts, 1);
        g.Children.Add(texts);
        var card = Card(g, new Thickness(16, 12, 16, 12), margin);
        card.Cursor = Cursors.Hand;
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && IsInside(d, sw)) return;
            sw.IsChecked = !(sw.IsChecked ?? false);
        };
        return card;
    }

    private static bool IsInside(DependencyObject d, DependencyObject ancestor)
    {
        for (var x = d; x != null; x = VisualTreeHelper.GetParent(x))
            if (x == ancestor) return true;
        return false;
    }

    /// <summary>Control segmentado: el elegido con fondo gris.</summary>
    public static Border Segmented(IList<string> items, int selected, Action<int> changed)
    {
        string group = "seg" + (++_group);
        var panel = new WrapPanel();
        for (int i = 0; i < items.Count; i++)
        {
            int idx = i;
            var rb = new RadioButton { Style = S("Seg"), GroupName = group, Content = items[i], IsChecked = i == selected };
            rb.Checked += (_, _) => changed(idx);
            panel.Children.Add(rb);
        }
        return new Border
        {
            Child = panel,
            BorderBrush = B("B.Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(3),
            Background = B("B.Card"),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    /// <summary>Tarjeta con título, valor a la derecha, deslizador y ayuda.</summary>
    public static Border SliderCard(string title, double min, double max, double value, Func<double, string> label,
        string help, Action<double> changed, Thickness? margin = null)
    {
        var stack = new StackPanel();
        var head = new Grid();
        head.Children.Add(T(title, 13.5, "B.Text", FontWeights.SemiBold));
        var val = T(label(value), 12.5, "B.Sub");
        val.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(val);
        stack.Children.Add(head);
        var slider = new Slider { Style = S("Fader"), Minimum = min, Maximum = max, Value = value, Margin = new Thickness(0, 10, 0, 0) };
        slider.ValueChanged += (_, e) =>
        {
            val.Text = label(e.NewValue);
            changed(e.NewValue);
        };
        stack.Children.Add(slider);
        if (help.Length > 0) stack.Children.Add(T(help, 12, "B.Sub", null, new Thickness(0, 8, 0, 0)));
        return Card(stack, null, margin);
    }

    public static Button Button(string text, Action click, bool primary = false, string? glyph = null)
    {
        object content = text;
        if (glyph != null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Icon(glyph, 13, "B.Text");
            ic.Margin = new Thickness(0, 0, 8, 0);
            sp.Children.Add(ic);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            content = sp;
        }
        var b = new Button { Style = S(primary ? "BtnPrimary" : "Btn"), Content = content };
        b.Click += (_, _) => click();
        return b;
    }

    public static Button IconButton(string glyph, string tip, Action click, double size = 11)
    {
        var b = new Button { Style = S("BtnIcon"), Content = glyph, ToolTip = tip, FontSize = size };
        b.Click += (_, _) => click();
        return b;
    }

    public static TextBox Field(string text, string placeholder, double width = double.NaN)
    {
        return new TextBox { Style = S("Field"), Text = text, Width = width, Tag = placeholder };
    }

    /// <summary>Tecla dibujada como en un teclado.</summary>
    public static Border KeyCap(string text) => new()
    {
        Background = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x29)),
        BorderBrush = B("B.Line"),
        BorderThickness = new Thickness(1, 1, 1, 2),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(7, 2, 7, 2),
        Margin = new Thickness(4, 0, 0, 0),
        Child = new TextBlock { Text = text, FontSize = 11.5, Foreground = B("B.Text"), FontWeight = FontWeights.SemiBold },
    };

    public static UIElement KeyRow(string label, params string[] keys)
    {
        var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(T(label, 12.5, "B.Sub", null, new Thickness(0, 0, 8, 0)));
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in keys) sp.Children.Add(KeyCap(k));
        Grid.SetColumn(sp, 1);
        g.Children.Add(sp);
        return g;
    }

    /// <summary>Tarjetas que se eligen (una a la vez), en una rejilla.</summary>
    public static UniformGrid PickGrid<T>(IList<T> items, int columns, int selected, Func<T, int, UIElement> content, Action<int> changed)
    {
        string group = "pick" + (++_group);
        var grid = new UniformGrid { Columns = columns };
        for (int i = 0; i < items.Count; i++)
        {
            int idx = i;
            var rb = new RadioButton
            {
                Style = S("PickCard"),
                GroupName = group,
                IsChecked = i == selected,
                Content = content(items[i], i),
                Margin = new Thickness(0, 0, i % columns == columns - 1 ? 0 : 10, 10),
            };
            rb.Checked += (_, _) => changed(idx);
            grid.Children.Add(rb);
        }
        return grid;
    }

    /// <summary>Muestra de color de una paleta (barra con degradado).</summary>
    public static Border Swatch(Palette p, double height = 26) => new()
    {
        Height = height,
        CornerRadius = new CornerRadius(6),
        Background = new LinearGradientBrush(p.ToGradient(), new Point(0, 0), new Point(1, 0)),
    };

    public static Border Pill(string text, string brush = "B.Sub") => new()
    {
        BorderBrush = B("B.Line"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(20),
        Padding = new Thickness(9, 2, 9, 3),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = 11.5, Foreground = B(brush) },
    };

    /// <summary>Fila "Nombre ........ Valor" de una tabla de propiedades.</summary>
    public static UIElement PropRow(string name, string value, bool last = false)
    {
        var g = new Grid();
        g.Children.Add(T(name, 12.5, "B.Sub"));
        var v = T(value, 12.5, "B.Text", FontWeights.SemiBold);
        v.HorizontalAlignment = HorizontalAlignment.Right;
        g.Children.Add(v);
        return new Border
        {
            Child = g,
            Padding = new Thickness(14, 10, 14, 10),
            BorderBrush = B("B.Line"),
            BorderThickness = new Thickness(0, 0, 0, last ? 0 : 1),
        };
    }
}
