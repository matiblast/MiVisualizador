using System;

namespace MiVisualizador;

/// <summary>Todo lo que los efectos necesitan saber del audio en este fotograma.</summary>
internal sealed class AudioFrame
{
    public const int BarCount = 72;
    public const int FineCount = 128;
    public const int WaveSize = 1024;

    /// <summary>Barras suavizadas (0..1), escala logarítmica 35 Hz – 16 kHz.</summary>
    public double[] Bars { get; } = new double[BarCount];
    /// <summary>Tapas que caen con gravedad.</summary>
    public double[] Peaks { get; } = new double[BarCount];
    /// <summary>Espectro más fino (128 bandas), suavizado ligero.</summary>
    public double[] Fine { get; } = new double[FineCount];
    /// <summary>Forma de onda reciente (mono, -1..1).</summary>
    public float[] Wave { get; } = new float[WaveSize];

    public double Bass;      // 0..1
    public double Mid;       // 0..1
    public double Treble;    // 0..1
    public double Volume;    // 0..1
    public double LevelL;    // RMS lineal del canal izquierdo
    public double LevelR;    // RMS lineal del canal derecho
    public bool Beat;        // golpe de bajo en este fotograma
    public double BeatPulse; // 1 al golpear, decae a 0
    public bool HasSignal;
}

/// <summary>
/// Convierte las muestras de audio en un <see cref="AudioFrame"/>: espectro logarítmico,
/// subida rápida / caída suave, tapas con gravedad, niveles por zona y detección de golpes.
/// </summary>
internal sealed class SpectrumAnalyzer
{
    private const int FftSize = 2048;
    private const double MinFreq = 35;
    private const double MaxFreq = 16000;
    private const double RangeDb = 56;

    /// <summary>0..1: cuánto hay que subir el volumen para que las barras se muevan.</summary>
    public double Sensitivity { get; set; } = 0.5;
    /// <summary>0..1: lo despacio que bajan las barras.</summary>
    public double Smoothing { get; set; } = 0.5;
    /// <summary>0..1: lo fácil que salta un golpe de bajo.</summary>
    public double BeatSensitivity { get; set; } = 0.5;
    private double FloorDb => -50 - Sensitivity * 28;

    // Índices de AudioFrame.Fine para cada zona (escala log 35 Hz – 16 kHz).
    private const int BassEnd = 30;                         // ~150 Hz
    private const int MidStart = 51, MidEnd = 89;           // ~400 Hz – 2,5 kHz
    private const int TrebleStart = 99, TrebleEnd = 122;    // ~4 kHz – 12 kHz

    private readonly float[] _samples = new float[FftSize];
    private readonly double[] _re = new double[FftSize];
    private readonly double[] _im = new double[FftSize];
    private readonly double[] _window = new double[FftSize];
    private readonly double[] _barTargets = new double[AudioFrame.BarCount];
    private readonly double[] _fineTargets = new double[AudioFrame.FineCount];
    private readonly double[] _spread = new double[AudioFrame.BarCount];
    private readonly double[] _peakHold = new double[AudioFrame.BarCount];
    private readonly double[] _peakSpeed = new double[AudioFrame.BarCount];

    private double _bassAverage = 0.2;
    private double _sinceBeat = 1;

    public AudioFrame Frame { get; } = new();

    public SpectrumAnalyzer()
    {
        for (int i = 0; i < FftSize; i++)
            _window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (FftSize - 1));
    }

    public void Update(AudioCapture audio, double dt)
    {
        dt = Math.Clamp(dt, 0.001, 0.1);
        var f = Frame;

        bool has = audio.CopyLatest(_samples);
        f.HasSignal = has;
        if (has)
        {
            for (int i = 0; i < FftSize; i++)
            {
                _re[i] = _samples[i] * _window[i];
                _im[i] = 0;
            }
            Fft(_re, _im);
            ComputeBands(audio.SampleRate, _barTargets);
            ComputeBands(audio.SampleRate, _fineTargets);
            Array.Copy(_samples, FftSize - AudioFrame.WaveSize, f.Wave, 0, AudioFrame.WaveSize);
        }
        else
        {
            Array.Clear(_barTargets);
            Array.Clear(_fineTargets);
            Array.Clear(f.Wave);
        }

        UpdateBars(f, dt);

        double fineUp = 1 - Math.Exp(-dt * 28), fineDown = 1 - Math.Exp(-dt * (16 - Smoothing * 13));
        for (int i = 0; i < AudioFrame.FineCount; i++)
        {
            double t = _fineTargets[i];
            f.Fine[i] += (t - f.Fine[i]) * (t > f.Fine[i] ? fineUp : fineDown);
        }

        double bassNow = Average(_fineTargets, 0, BassEnd);
        double midNow = Average(_fineTargets, MidStart, MidEnd);
        double trebleNow = Average(_fineTargets, TrebleStart, TrebleEnd);
        f.Bass = Follow(f.Bass, bassNow, dt, 30, 7);
        f.Mid = Follow(f.Mid, midNow, dt, 30, 7);
        f.Treble = Follow(f.Treble, trebleNow, dt, 35, 9);

        double sum = 0;
        foreach (float s in f.Wave) sum += s * s;
        double rms = Math.Sqrt(sum / AudioFrame.WaveSize);
        f.Volume = Follow(f.Volume, Math.Clamp(rms * 3.2, 0, 1), dt, 20, 4);

        var (l, r) = audio.Levels;
        f.LevelL = l;
        f.LevelR = r;

        // Golpe de bajo: la energía grave supera claramente su media reciente.
        _bassAverage += (bassNow - _bassAverage) * (1 - Math.Exp(-dt * 1.5));
        _sinceBeat += dt;
        double beatRatio = 1.55 - BeatSensitivity * 0.5;
        f.Beat = has && bassNow > 0.3 && bassNow > _bassAverage * beatRatio + 0.05 && _sinceBeat > 0.2;
        if (f.Beat)
        {
            _sinceBeat = 0;
            f.BeatPulse = 1;
        }
        else
        {
            f.BeatPulse *= Math.Exp(-dt * 5);
        }
    }

    private void UpdateBars(AudioFrame f, double dt)
    {
        int n = AudioFrame.BarCount;
        for (int i = 0; i < n; i++)
        {
            double l = _barTargets[Math.Max(0, i - 1)];
            double r = _barTargets[Math.Min(n - 1, i + 1)];
            _spread[i] = Math.Max(_barTargets[i] * 0.6 + (l + r) * 0.2, _barTargets[i] * 0.85);
        }

        double attack = 1 - Math.Exp(-dt * 32);
        double release = 1 - Math.Exp(-dt * (13 - Smoothing * 10.5));
        for (int i = 0; i < n; i++)
        {
            double t = _spread[i];
            double v = f.Bars[i];
            v += (t - v) * (t > v ? attack : release);
            f.Bars[i] = v;

            if (v >= f.Peaks[i])
            {
                f.Peaks[i] = v;
                _peakHold[i] = 0.32;
                _peakSpeed[i] = 0;
            }
            else if ((_peakHold[i] -= dt) <= 0)
            {
                _peakSpeed[i] += dt * 2.4;
                f.Peaks[i] = Math.Max(v, f.Peaks[i] - _peakSpeed[i] * dt);
            }
        }
    }

    private static double Follow(double current, double target, double dt, double up, double down) =>
        current + (target - current) * (1 - Math.Exp(-dt * (target > current ? up : down)));

    private static double Average(double[] a, int from, int to)
    {
        double s = 0;
        for (int i = from; i <= to; i++) s += a[i];
        return s / (to - from + 1);
    }

    private void ComputeBands(int sampleRate, double[] targets)
    {
        int count = targets.Length;
        double maxF = Math.Min(MaxFreq, sampleRate / 2.0 * 0.95);
        double binHz = (double)sampleRate / FftSize;
        double ratio = maxF / MinFreq;
        double scale = 2.0 / (FftSize * 0.5);

        for (int b = 0; b < count; b++)
        {
            double f0 = MinFreq * Math.Pow(ratio, (double)b / count);
            double f1 = MinFreq * Math.Pow(ratio, (double)(b + 1) / count);
            int lo = Math.Max(1, (int)Math.Floor(f0 / binHz));
            int hi = Math.Min(Math.Max(lo, (int)Math.Floor(f1 / binHz)), FftSize / 2 - 1);

            double best = 0;
            for (int k = lo; k <= hi; k++)
            {
                double m = _re[k] * _re[k] + _im[k] * _im[k];
                if (m > best) best = m;
            }

            double db = 20 * Math.Log10(Math.Sqrt(best) * scale + 1e-10);
            db += 3.0 * Math.Log2(Math.Sqrt(f0 * f1) / 1000.0); // compensa la caída natural de agudos
            targets[b] = Math.Clamp((db - FloorDb) / RangeDb, 0, 1);
        }
    }

    /// <summary>FFT radix-2 iterativa, en el sitio.</summary>
    private static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (re[i], re[j]) = (re[j], re[i]);
                (im[i], im[j]) = (im[j], im[i]);
            }
        }

        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            double wRe = Math.Cos(ang), wIm = Math.Sin(ang);
            int half = len >> 1;
            for (int i = 0; i < n; i += len)
            {
                double cRe = 1, cIm = 0;
                for (int k = 0; k < half; k++)
                {
                    int a = i + k, b = a + half;
                    double tRe = re[b] * cRe - im[b] * cIm;
                    double tIm = re[b] * cIm + im[b] * cRe;
                    re[b] = re[a] - tRe;
                    im[b] = im[a] - tIm;
                    re[a] += tRe;
                    im[a] += tIm;
                    double nRe = cRe * wRe - cIm * wIm;
                    cIm = cRe * wIm + cIm * wRe;
                    cRe = nRe;
                }
            }
        }
    }
}
