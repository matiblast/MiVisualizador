using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

namespace MiVisualizador.Widgets;

/// <summary>
/// Mide CPU, GPU (uso y temperatura), memoria y red una vez por segundo en segundo plano,
/// para que dibujar el widget no cueste nada.
/// </summary>
internal static class SystemSampler
{
    private static int _started;
    private static Timer? _timer;

    public static volatile float Cpu = -1;        // 0..100
    public static volatile float Gpu = -1;        // 0..100, -1 = no disponible
    public static volatile float GpuTemp = -1;    // °C, -1 = no disponible
    public static volatile float Memory = -1;     // 0..100
    public static double MemoryUsedGb, MemoryTotalGb;
    public static double NetDownBps, NetUpBps;

    private static ulong _lastIdle, _lastKernel, _lastUser;
    private static long _lastRx, _lastTx;
    private static DateTime _lastNet;

    // NVIDIA (nvml.dll viene con el controlador); si no existe se usa el contador de Windows.
    private static bool _nvmlTried, _nvmlOk;
    private static IntPtr _nvmlDevice;
    private static IntPtr _pdhQuery, _pdhCounter;
    private static bool _pdhTried;

    public static void EnsureStarted()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1) return;
        _timer = new Timer(_ => Sample(), null, 0, 1000);
    }

    private static void Sample()
    {
        try { SampleCpu(); } catch { }
        try { SampleMemory(); } catch { }
        try { SampleNet(); } catch { }
        try { SampleGpu(); } catch { }
    }

    private static void SampleCpu()
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt)) return;
        ulong idle = ToUlong(idleFt), kernel = ToUlong(kernelFt), user = ToUlong(userFt);
        if (_lastKernel != 0)
        {
            ulong dIdle = idle - _lastIdle, dTotal = (kernel - _lastKernel) + (user - _lastUser);
            if (dTotal > 0) Cpu = (float)Math.Clamp(100.0 * (1 - (double)dIdle / dTotal), 0, 100);
        }
        _lastIdle = idle; _lastKernel = kernel; _lastUser = user;
    }

    private static void SampleMemory()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref m)) return;
        Memory = m.dwMemoryLoad;
        MemoryTotalGb = m.ullTotalPhys / 1073741824.0;
        MemoryUsedGb = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
    }

    private static void SampleNet()
    {
        long rx = 0, tx = 0;
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback))
        {
            var st = ni.GetIPStatistics();
            rx += st.BytesReceived;
            tx += st.BytesSent;
        }
        var now = DateTime.UtcNow;
        if (_lastNet != default)
        {
            double sec = Math.Max(0.2, (now - _lastNet).TotalSeconds);
            NetDownBps = Math.Max(0, (rx - _lastRx) / sec);
            NetUpBps = Math.Max(0, (tx - _lastTx) / sec);
        }
        _lastRx = rx; _lastTx = tx; _lastNet = now;
    }

    private static void SampleGpu()
    {
        if (!_nvmlTried)
        {
            _nvmlTried = true;
            try
            {
                _nvmlOk = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out _nvmlDevice) == 0;
            }
            catch
            {
                _nvmlOk = false; // no hay NVIDIA
            }
        }

        if (_nvmlOk)
        {
            if (nvmlDeviceGetUtilizationRates(_nvmlDevice, out var u) == 0) Gpu = u.gpu;
            if (nvmlDeviceGetTemperature(_nvmlDevice, 0, out uint t) == 0) GpuTemp = t;
            return;
        }

        // Otras tarjetas: suma del uso 3D de todos los procesos (contador de rendimiento de Windows).
        if (!_pdhTried)
        {
            _pdhTried = true;
            if (PdhOpenQuery(null, IntPtr.Zero, out _pdhQuery) != 0) return;
            if (PdhAddEnglishCounter(_pdhQuery, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out _pdhCounter) != 0)
            {
                _pdhCounter = IntPtr.Zero;
                return;
            }
            PdhCollectQueryData(_pdhQuery);
            return;
        }
        if (_pdhCounter == IntPtr.Zero || PdhCollectQueryData(_pdhQuery) != 0) return;

        uint size = 0;
        PdhGetFormattedCounterArray(_pdhCounter, PDH_FMT_DOUBLE, ref size, out uint count, IntPtr.Zero);
        if (size == 0) return;
        IntPtr buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(_pdhCounter, PDH_FMT_DOUBLE, ref size, out count, buf) != 0) return;
            double sum = 0;
            for (int i = 0; i < count; i++)
                sum += BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, i * 24 + 16));
            Gpu = (float)Math.Clamp(sum, 0, 100);
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }

    public static string Rate(double bytesPerSecond)
    {
        double kb = bytesPerSecond / 1024;
        return kb < 1000 ? $"{kb:0} KB/s" : $"{kb / 1024:0.0} MB/s";
    }

    private static ulong ToUlong(System.Runtime.InteropServices.ComTypes.FILETIME f) =>
        ((ulong)(uint)f.dwHighDateTime << 32) | (uint)f.dwLowDateTime;

    // ---- Win32 ----

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlUtilization { public uint gpu, memory; }

    private const uint PDH_FMT_DOUBLE = 0x00000200;

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out System.Runtime.InteropServices.ComTypes.FILETIME idle,
        out System.Runtime.InteropServices.ComTypes.FILETIME kernel, out System.Runtime.InteropServices.ComTypes.FILETIME user);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    [DllImport("nvml.dll")] private static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out NvmlUtilization u);
    [DllImport("nvml.dll")] private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint temp);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhOpenQuery(string? source, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern int PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern int PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, out uint itemCount, IntPtr items);
}
