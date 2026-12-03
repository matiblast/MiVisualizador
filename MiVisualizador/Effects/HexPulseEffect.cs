using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MiVisualizador.Effects;

/// <summary>Rejilla de hexágonos que se encienden por zonas según la frecuencia.</summary>
internal sealed class HexPulseEffect : Effect
{
    private sealed class Cell
    {
        public Geometry Shape = null!;
        public int Band;
        public double Height;  // 0 abajo, 1 arriba
        public double Column;  // 0..1 de izquierda a derecha
        public double Glow;
        public int RingBand;
    }

    private readonly List<Cell> _cells = new();
    private Size _layoutSize;

    public override bool FullBleed => true;
    private static readonly string[] ModeNames = { "Rejilla", "Contorno", "Ondas" };
    public override string[] Modes => ModeNames;

    private void Layout(double w, double h)
    {
        _layoutSize = new Size(w, h);
        _cells.Clear();
        double r = Math.Max(10, h / 9);
        double hw = Math.Sqrt(3) * r;
        int cols = (int)Math.Ceiling(w / hw) + 1;
        int rows = (int)Math.Ceiling(h / (1.5 * r)) + 1;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                double cx = col * hw + (row % 2 == 1 ? hw / 2 : 0);
                double cy = h - row * 1.5 * r;
                var pts = new Point[6];
                for (int k = 0; k < 6; k++)
                {
                    double ang = Math.PI / 180 * (60 * k - 30);
                    pts[k] = new Point(cx + Math.Cos(ang) * r * 0.9, cy + Math.Sin(ang) * r * 0.9);
                }
                double u = Math.Clamp(cx / w, 0, 1);
                double dx = (cx - w / 2) / (w / 2), dy = (cy - h / 2) / (h / 2);
                double dist = Math.Clamp(Math.Sqrt(dx * dx + dy * dy) / 1.2, 0, 1);
                _cells.Add(new Cell
                {
                    Shape = Paint.Poly(pts, 6, closed: true, filled: true),
                    Band = 3 + (int)(u * 112),
                    Height = Math.Clamp(1 - cy / h, 0, 1),
                    Column = u,
                    RingBand = 3 + (int)(dist * 100),
                });
            }
        }
    }

    public override void Update(VisualContext c)
    {
        if (_layoutSize != new Size(c.Width, c.Height)) Layout(c.Width, c.Height);
        var fine = c.Audio.Fine;
        foreach (var cell in _cells)
        {
            int band = Mode == 2 ? cell.RingBand : cell.Band;
            double level = (fine[band] + fine[Math.Min(AudioFrame.FineCount - 1, band + 2)]) / 2;
            double lit = Mode == 2
                ? Math.Clamp((level - 0.35) * 2.2, 0, 1)
                : Math.Clamp((level * 1.15 - cell.Height) * 4, 0, 1);
            cell.Glow = Math.Max(lit, cell.Glow - c.Dt * 2.2);
        }
    }

    public override void Render(DrawingContext dc, VisualContext c)
    {
        double flash = c.Audio.BeatPulse * 0.12;
        foreach (var cell in _cells)
        {
            Color col = c.Palette.Sample(cell.Column);
            double g = cell.Glow;
            if (Mode == 1)
            {
                if (g > 0.02) dc.DrawGeometry(null, Paint.Pen(col, g * 0.25, 7), cell.Shape);
                dc.DrawGeometry(null, Paint.Pen(Palette.Lerp(col, Colors.White, g * 0.4), 0.08 + g * 0.9 + flash, 1.2 + g * 1.5), cell.Shape);
                continue;
            }
            Brush? fill = g > 0.02 || flash > 0.01 ? Paint.Brush(col, 0.04 + g * 0.72 + flash) : null;
            dc.DrawGeometry(fill, Paint.Pen(col, 0.10 + g * 0.6, 1.4), cell.Shape);
        }
    }
}
