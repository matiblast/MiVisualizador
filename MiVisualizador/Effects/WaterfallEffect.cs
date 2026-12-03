using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiVisualizador.Effects;

/// <summary>Espectrograma que cae como cascada: cada fila es un instante, el color es la intensidad.</summary>
internal sealed class WaterfallEffect : Effect
{
    private const int Cols = AudioFrame.FineCount;
    private const int Rows = 150;
    private const double RowsPerSecond = 45;

    private readonly WriteableBitmap _bitmap = new(Cols, Rows, 96, 96, PixelFormats.Bgra32, null);
    private readonly int[] _pixels = new int[Cols * Rows];
    private readonly int[] _lut = new int[256];
    private Palette? _lutPalette;
    private double _pending;

    private static readonly string[] ModeNames = { "Cae", "Sube", "Espejo" };
    public override string[] Modes => ModeNames;

    public override void Update(VisualContext c)
    {
        if (!ReferenceEquals(_lutPalette, c.Palette)) BuildLut(c.Palette);

        _pending += c.Dt * RowsPerSecond;
        int add = Math.Min(Rows, (int)_pending);
        if (add <= 0) return;
        _pending -= add;

        // Desplaza todo hacia abajo y escribe las filas nuevas arriba.
        Array.Copy(_pixels, 0, _pixels, add * Cols, (Rows - add) * Cols);
        for (int r = 0; r < add; r++)
            for (int x = 0; x < Cols; x++)
            {
                double v = c.Audio.Fine[x];
                _pixels[r * Cols + x] = _lut[(int)(Math.Clamp(v, 0, 1) * 255)];
            }

        _bitmap.WritePixels(new Int32Rect(0, 0, Cols, Rows), _pixels, Cols * 4, 0);
    }

    private void BuildLut(Palette p)
    {
        _lutPalette = p;
        for (int i = 0; i < 256; i++)
        {
            double v = i / 255.0;
            // Débil = transparente y frío; fuerte = opaco, cálido y casi blanco en la cima.
            double sv = Math.Clamp((v - 0.15) / 0.8, 0, 1); Color col = Palette.Lerp(Palette.Lerp(Color.FromRgb(0x1C, 0x10, 0x48), p.Sample(sv), Math.Min(1, sv * 1.6)), Colors.White, Math.Max(0, sv - 0.8) * 2);
            double alpha = Math.Pow(sv, 1.5) * 0.92;
            _lut[i] = (int)((uint)(alpha * 255) << 24 | (uint)col.R << 16 | (uint)col.G << 8 | col.B);
        }
        Array.Clear(_pixels);
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        var line = Paint.Brush(Colors.White, 0.12 + c.Audio.Volume * 0.3);
        if (Mode == 0)
        {
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, c.Height));
            dc.DrawRectangle(line, null, new Rect(0, 0, c.Width, 1.5));
        }
        else if (Mode == 1)
        {
            dc.PushTransform(new ScaleTransform(1, -1, 0, c.Height / 2));
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, c.Height));
            dc.Pop();
            dc.DrawRectangle(line, null, new Rect(0, c.Height - 1.5, c.Width, 1.5));
        }
        else
        {
            // Desde el centro hacia arriba y hacia abajo.
            double half = c.Height / 2;
            dc.DrawImage(_bitmap, new Rect(0, half, c.Width, half));
            dc.PushTransform(new ScaleTransform(1, -1, 0, half / 2));
            dc.DrawImage(_bitmap, new Rect(0, 0, c.Width, half));
            dc.Pop();
            dc.DrawRectangle(line, null, new Rect(0, half - 0.75, c.Width, 1.5));
        }
    }
}
