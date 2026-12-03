using System;
using System.Collections.Generic;

namespace MiVisualizador.Widgets;

/// <summary>Widgets de texto e información (los efectos se añaden aparte con su adaptador).</summary>
internal static class WidgetCatalog
{
    public static readonly IReadOnlyList<(string Id, Func<DesktopWidget> Create)> All =
        new List<(string Id, Func<DesktopWidget> Create)>
        {
            ("nowplaying", () => new PlayerWidget()),
            ("nowtext", () => new NowPlayingTextWidget()),
            ("lyrics", () => new LyricsWidget()),
            ("clock", () => new ClockWidget()),
            ("calendar", () => new CalendarWidget()),
            ("stats", () => new SystemStatsWidget()),
            ("disk", () => new DiskSpaceWidget()),
            ("liststats", () => new ListeningStatsWidget()),
        };
}
