using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32;

namespace MiVisualizador;

/// <summary>Atajos de teclado globales (funcionan aunque la app no tenga el foco).</summary>
internal sealed class Hotkeys : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = new();
    private int _next = 1;

    public Hotkeys()
    {
        _source = new HwndSource(new HwndSourceParameters("MiVisualizador.Atajos") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(Hook);
    }

    /// <summary>Ctrl + Alt + <paramref name="key"/>. Devuelve false si otra app ya lo usa.</summary>
    public bool Add(char key, Action action)
    {
        int id = _next++;
        bool ok = RegisterHotKey(_source.Handle, id, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, char.ToUpperInvariant(key));
        if (ok) _actions[id] = action;
        return ok;
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var a))
        {
            handled = true;
            try { a(); } catch { }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        foreach (int id in _actions.Keys) UnregisterHotKey(_source.Handle, id);
        _actions.Clear();
        _source.Dispose();
    }
}

/// <summary>Arrancar con Windows: un lanzador .vbs que abre la app sin ventana de consola.</summary>
internal static class StartupLauncher
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "MiVisualizador";

    public static bool IsEnabled()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(ValueName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (!on)
            {
                k.DeleteValue(ValueName, false);
                return;
            }
            string dll = typeof(StartupLauncher).Assembly.Location;
            string host = Environment.ProcessPath ?? "dotnet";
            // Smart App Control bloquea el .exe sin firmar: se abre la .dll con dotnet.
            string command = host.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase)
                ? $"\"\"{host}\"\" \"\"{dll}\"\""
                : $"\"\"{host}\"\"";
            Directory.CreateDirectory(AppSettings.FolderPath);
            string vbs = Path.Combine(AppSettings.FolderPath, "Iniciar.vbs");
            File.WriteAllText(vbs, $"CreateObject(\"WScript.Shell\").Run \"{command}\", 0, False\r\n");
            k.SetValue(ValueName, $"wscript.exe \"{vbs}\"");
        }
        catch
        {
            // Sin permiso para el registro: se ignora.
        }
    }
}
