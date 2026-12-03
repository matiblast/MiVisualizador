using System;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace MiVisualizador;

/// <summary>
/// Captura lo que suena por los altavoces (loopback WASAPI). Nunca abre el micrófono.
/// Mezcla a mono y guarda las últimas muestras en un búfer circular.
/// Si cambia el dispositivo de salida por defecto, se reengancha solo.
/// </summary>
internal sealed class AudioCapture : IDisposable, IMMNotificationClient
{
    private const int RingSize = 1 << 14; // potencia de 2
    private const float SoundThreshold = 0.0015f;

    private readonly object _ringLock = new();
    private readonly float[] _ring = new float[RingSize];
    private int _writePos;

    private readonly object _captureLock = new();
    private WasapiCapture? _capture;
    private MMDeviceEnumerator? _enumerator;
    private volatile bool _disposed;

    private string _deviceId = "";

    public sealed record Device(string Id, string Name, bool IsOutput);

    /// <summary>Altavoces y salidas (se escucha lo que suena) y, aparte, entradas como micrófono o Stereo Mix.</summary>
    public static System.Collections.Generic.List<Device> ListDevices()
    {
        var list = new System.Collections.Generic.List<Device>();
        try
        {
            using var en = new MMDeviceEnumerator();
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                list.Add(new Device(d.ID, d.FriendlyName, true));
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                list.Add(new Device(d.ID, d.FriendlyName, false));
        }
        catch
        {
            // Sin acceso a los dispositivos: solo queda el automático.
        }
        return list;
    }

    /// <summary>"" = salida predeterminada (nunca abre un micrófono por su cuenta).</summary>
    public void SetDevice(string? id)
    {
        id ??= "";
        if (id == _deviceId) return;
        _deviceId = id;
        StartCapture();
    }

    public string DeviceId => _deviceId;

    private long _lastDataMs;
    private long _lastSoundMs;
    private volatile float _levelL;
    private volatile float _levelR;

    /// <summary>Nivel RMS de los canales izquierdo y derecho del último bloque (0 si no hay audio).</summary>
    public (float Left, float Right) Levels =>
        Environment.TickCount64 - System.Threading.Interlocked.Read(ref _lastDataMs) > 250
            ? (0f, 0f)
            : (_levelL, _levelR);

    public int SampleRate { get; private set; } = 48000;

    /// <summary>Hay sonido audible en el último segundo y medio.</summary>
    public bool IsSoundActive => Environment.TickCount64 - System.Threading.Interlocked.Read(ref _lastSoundMs) < 1500;

    public void Start()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
            _enumerator.RegisterEndpointNotificationCallback(this);
        }
        catch
        {
            _enumerator = null;
        }
        StartCapture();
    }

    private void StartCapture()
    {
        lock (_captureLock)
        {
            if (_disposed) return;
            StopCaptureLocked();
            try
            {
                // Sin dispositivo elegido = SALIDA por defecto en modo loopback.
                WasapiCapture cap = CreateCapture();
                cap.DataAvailable += OnDataAvailable;
                cap.RecordingStopped += OnRecordingStopped;
                SampleRate = cap.WaveFormat.SampleRate;
                _capture = cap;
                cap.StartRecording();
            }
            catch
            {
                StopCaptureLocked();
                ScheduleRestart(3000);
            }
        }
    }

    private WasapiCapture CreateCapture()
    {
        if (_deviceId.Length > 0 && _enumerator != null)
        {
            try
            {
                var dev = _enumerator.GetDevice(_deviceId);
                if (dev != null && dev.State == DeviceState.Active)
                    return dev.DataFlow == DataFlow.Render ? new WasapiLoopbackCapture(dev) : new WasapiCapture(dev);
            }
            catch
            {
                // El dispositivo ya no existe: se usa el automático.
            }
        }
        return new WasapiLoopbackCapture();
    }

    private void StopCaptureLocked()
    {
        var cap = _capture;
        _capture = null;
        if (cap == null) return;
        cap.DataAvailable -= OnDataAvailable;
        cap.RecordingStopped -= OnRecordingStopped;
        try { cap.StopRecording(); } catch { }
        try { cap.Dispose(); } catch { }
    }

    private void ScheduleRestart(int delayMs)
    {
        if (_disposed) return;
        Task.Delay(delayMs).ContinueWith(_ => StartCapture());
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        // Se detuvo sin que lo pidiéramos (dispositivo quitado, cambio de formato...): reintentar.
        if (!_disposed && ReferenceEquals(sender, _capture))
            ScheduleRestart(1000);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (sender is not WasapiCapture cap || e.BytesRecorded <= 0) return;

        WaveFormat fmt = cap.WaveFormat;
        int channels = Math.Max(1, fmt.Channels);
        int bytesPerSample = fmt.BitsPerSample / 8;
        if (bytesPerSample <= 0) return;
        bool isFloat = fmt.Encoding == WaveFormatEncoding.IeeeFloat
                       || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32);

        int frameBytes = bytesPerSample * channels;
        int frames = e.BytesRecorded / frameBytes;
        byte[] buf = e.Buffer;
        float peak = 0f;
        double sumL = 0, sumR = 0;
        int rightCh = channels > 1 ? 1 : 0;
        for (int f = 0; f < frames; f++)
        {
            int offset = f * frameBytes;
            float l = ReadSample(buf, offset, bytesPerSample, isFloat);
            float r = ReadSample(buf, offset + rightCh * bytesPerSample, bytesPerSample, isFloat);
            sumL += l * l;
            sumR += r * r;
        }
        if (frames > 0)
        {
            _levelL = (float)Math.Sqrt(sumL / frames);
            _levelR = (float)Math.Sqrt(sumR / frames);
        }

        lock (_ringLock)
        {
            int pos = _writePos;
            for (int f = 0; f < frames; f++)
            {
                int offset = f * frameBytes;
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                {
                    int o = offset + c * bytesPerSample;
                    sum += ReadSample(buf, o, bytesPerSample, isFloat);
                }
                float v = sum / channels;
                _ring[pos] = v;
                pos = (pos + 1) & (RingSize - 1);
                float a = v < 0 ? -v : v;
                if (a > peak) peak = a;
            }
            _writePos = pos;
        }

        long now = Environment.TickCount64;
        System.Threading.Interlocked.Exchange(ref _lastDataMs, now);
        if (peak > SoundThreshold)
            System.Threading.Interlocked.Exchange(ref _lastSoundMs, now);
    }

    private static float ReadSample(byte[] buf, int o, int bytes, bool isFloat)
    {
        switch (bytes)
        {
            case 4 when isFloat:
                return BitConverter.ToSingle(buf, o);
            case 4:
                return BitConverter.ToInt32(buf, o) / 2147483648f;
            case 3:
                int s24 = (buf[o] | (buf[o + 1] << 8) | (buf[o + 2] << 16)) << 8 >> 8;
                return s24 / 8388608f;
            case 2:
                return BitConverter.ToInt16(buf, o) / 32768f;
            default:
                return 0f;
        }
    }

    /// <summary>
    /// Copia las últimas <paramref name="dest"/>.Length muestras en orden cronológico.
    /// Devuelve false si no llegó audio reciente (WASAPI deja de enviar datos en silencio).
    /// </summary>
    public bool CopyLatest(float[] dest)
    {
        if (Environment.TickCount64 - System.Threading.Interlocked.Read(ref _lastDataMs) > 250)
            return false;

        int n = Math.Min(dest.Length, RingSize);
        lock (_ringLock)
        {
            int start = (_writePos - n) & (RingSize - 1);
            for (int i = 0; i < n; i++)
                dest[i] = _ring[(start + i) & (RingSize - 1)];
        }
        return true;
    }

    // ---- Avisos de cambios de dispositivo ----

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Render && role == Role.Multimedia && _deviceId.Length == 0)
            ScheduleRestart(400);
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) { }
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        _disposed = true;
        try { _enumerator?.UnregisterEndpointNotificationCallback(this); } catch { }
        lock (_captureLock) StopCaptureLocked();
        try { _enumerator?.Dispose(); } catch { }
    }
}
