using System;

namespace MiVisualizador;

/// <summary>
/// Localiza la ventana del escritorio que queda detrás de los iconos,
/// donde se puede colgar nuestra ventana como si fuera parte del fondo.
/// </summary>
internal static class DesktopHost
{
    /// <param name="Parent">Ventana que nos contendrá.</param>
    /// <param name="InsertAfter">Hermana tras la cual nos colocamos en el orden Z (0 = arriba del todo).</param>
    public sealed record Host(IntPtr Parent, IntPtr InsertAfter);

    private const uint SpawnWorkerMessage = 0x052C;

    public static Host? Find()
    {
        IntPtr progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return null;

        // Pide a Explorer que cree la capa WorkerW entre el fondo y los iconos.
        Native.SendMessageTimeout(progman, SpawnWorkerMessage, new IntPtr(0xD), new IntPtr(1),
            Native.SMTO_NORMAL, 1000, out _);
        Native.SendMessageTimeout(progman, SpawnWorkerMessage, IntPtr.Zero, IntPtr.Zero,
            Native.SMTO_NORMAL, 1000, out _);

        IntPtr defViewInProgman = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);

        // Windows 11 24H2 y posteriores: la WorkerW vive DENTRO de Progman.
        // Nos colocamos como hijos de Progman, justo por debajo de los iconos.
        IntPtr innerWorker = Native.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (innerWorker != IntPtr.Zero && defViewInProgman != IntPtr.Zero)
            return new Host(progman, defViewInProgman);

        // Diseño clásico: la ventana con los iconos (SHELLDLL_DefView) es una WorkerW de primer nivel
        // y la WorkerW siguiente es la que pinta el fondo detrás de ellos.
        IntPtr target = IntPtr.Zero;
        Native.EnumWindows((top, _) =>
        {
            if (Native.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
            {
                target = Native.FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                return false;
            }
            return true;
        }, IntPtr.Zero);

        if (target != IntPtr.Zero)
            return new Host(target, Native.HWND_TOP);

        // Último recurso: dentro de Progman, por debajo de los iconos si existen.
        return defViewInProgman != IntPtr.Zero
            ? new Host(progman, defViewInProgman)
            : null;
    }
}
