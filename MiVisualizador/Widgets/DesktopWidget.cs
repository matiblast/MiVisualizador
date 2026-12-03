using System;
using System.Windows;
using System.Windows.Media;
using MiVisualizador.Effects;

namespace MiVisualizador.Widgets;

/// <summary>
/// Una pieza que vive en el escritorio: un visualizador, un objeto musical o un texto.
/// Cada widget activo tiene su propia ventana; el motor llama a Update y Render en cada fotograma.
/// </summary>
internal abstract class DesktopWidget
{
    public abstract string Id { get; }            // identificador estable, se guarda en los ajustes
    public abstract string Name { get; }          // nombre en español para el panel
    public abstract string Group { get; }         // "Visualizadores", "Objetos musicales", "Pantalla completa", "Texto e info"
    public virtual string Subtitle => "";         // línea corta para la tarjeta

    private static readonly string[] One = { "Normal" };
    public virtual string[] Modes => One;
    public int Mode { get; set; }

    public virtual Size DefaultSize => new(420, 160);   // en DIP
    public virtual bool Interactive => false;           // necesita clics (botones del reproductor)

    public virtual void Update(VisualContext c) { }
    public abstract void Render(DrawingContext dc, VisualContext c, Rect bounds);

    /// <summary><paramref name="p"/> en coordenadas de bounds. Devuelve true si se usó el clic.</summary>
    public virtual bool OnClick(Point p, VisualContext c) => false;
}
