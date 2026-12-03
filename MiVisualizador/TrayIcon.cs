using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MiVisualizador;

/// <summary>Icono en la bandeja: un clic abre el panel; el menú tiene lo más usado.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _notify;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _editItem;
    private readonly ToolStripMenuItem _profilesItem;
    private readonly IntPtr _hIcon;
    private readonly Icon _icon;

    public event Action? OpenPanelRequested;
    public event Action? FullscreenRequested;
    public event Action? ToggleVisibleRequested;
    public event Action<bool>? LockRequested;
    public event Action<string>? ProfileRequested;
    public event Action? ExitRequested;

    public TrayIcon()
    {
        (_icon, _hIcon) = CreateIcon();

        var open = new ToolStripMenuItem("Abrir el panel", null, (_, _) => OpenPanelRequested?.Invoke()) { Font = new Font(SystemFonts.MenuFont ?? SystemFonts.DefaultFont, FontStyle.Bold) };
        var full = new ToolStripMenuItem("Pantalla completa", null, (_, _) => FullscreenRequested?.Invoke()) { ShortcutKeyDisplayString = "Ctrl+Alt+F" };
        _profilesItem = new ToolStripMenuItem("Perfiles");
        _toggleItem = new ToolStripMenuItem("Ocultar widgets", null, (_, _) => ToggleVisibleRequested?.Invoke()) { ShortcutKeyDisplayString = "Ctrl+Alt+M" };
        _editItem = new ToolStripMenuItem("Bloquear widgets", null, (_, _) => LockRequested?.Invoke(!_editItem!.Checked));
        var exit = new ToolStripMenuItem("Salir", null, (_, _) => ExitRequested?.Invoke());

        var menu = new ContextMenuStrip();
        menu.Items.Add(open);
        menu.Items.Add(full);
        menu.Items.Add(_profilesItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_toggleItem);
        menu.Items.Add(_editItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);

        _notify = new NotifyIcon
        {
            Icon = _icon,
            Text = "MiVisualizador",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _notify.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) OpenPanelRequested?.Invoke();
        };
        SetProfiles(Array.Empty<string>(), "");
    }

    public void SetVisibleState(bool visible) => _toggleItem.Text = visible ? "Ocultar widgets" : "Mostrar widgets";
    public void SetLockState(bool locked) => _editItem.Checked = locked;

    public void SetProfiles(IReadOnlyCollection<string> names, string active)
    {
        _profilesItem.DropDownItems.Clear();
        if (names.Count == 0)
        {
            _profilesItem.DropDownItems.Add(new ToolStripMenuItem("Todavía no hay perfiles") { Enabled = false });
            return;
        }
        foreach (var n in names)
        {
            string name = n;
            _profilesItem.DropDownItems.Add(new ToolStripMenuItem(name, null, (_, _) => ProfileRequested?.Invoke(name)) { Checked = name == active });
        }
    }

    /// <summary>Dibuja el icono: cinco barras con degradado sobre un círculo oscuro.</summary>
    private static (Icon, IntPtr) CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using (var bg = new SolidBrush(Color.FromArgb(235, 20, 18, 34)))
                g.FillEllipse(bg, 0, 0, 31, 31);

            using var grad = new LinearGradientBrush(new Rectangle(0, 0, 32, 32),
                Color.FromArgb(61, 245, 200), Color.FromArgb(168, 85, 247), LinearGradientMode.Horizontal);
            int[] heights = { 8, 15, 20, 12, 16 };
            for (int i = 0; i < heights.Length; i++)
            {
                using var path = RoundedBar(6 + i * 4, 24 - heights[i], 3, heights[i]);
                g.FillPath(grad, path);
            }
        }
        IntPtr h = bmp.GetHicon();
        return (Icon.FromHandle(h), h);
    }

    private static GraphicsPath RoundedBar(float x, float y, float w, float h)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, w, w, 180, 180);
        p.AddLine(x + w, y + w / 2, x + w, y + h);
        p.AddLine(x + w, y + h, x, y + h);
        p.CloseFigure();
        return p;
    }

    public void Dispose()
    {
        _notify.Visible = false;
        _notify.ContextMenuStrip?.Dispose();
        _notify.Dispose();
        _icon.Dispose();
        Native.DestroyIcon(_hIcon);
    }
}
