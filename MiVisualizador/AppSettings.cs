using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiVisualizador;

/// <summary>Un widget en el escritorio: si está encendido, su modo y dónde está (píxeles de pantalla).</summary>
internal sealed class WidgetConfig
{
    public string Id { get; set; } = "";
    public bool On { get; set; }
    public int Mode { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    /// <summary>"desktop" (en el fondo), "top" (siempre encima) o "normal" (ventana).</summary>
    public string Placement { get; set; } = "desktop";
    public double Opacity { get; set; } = 1;
    /// <summary>Orden en "Activos ahora": más alto = más al frente.</summary>
    public int Order { get; set; }
    /// <summary>Bloqueado: no se mueve con el ratón y deja pasar los clics.</summary>
    public bool Locked { get; set; }
    /// <summary>Solo visualizadores: ocupa todo el monitor con cielo opaco y tapa el fondo de pantalla.</summary>
    public bool Cover { get; set; }

    public WidgetConfig Clone() => (WidgetConfig)MemberwiseClone();
}

internal sealed class AudioConfig
{
    /// <summary>"" = salida predeterminada (automático).</summary>
    public string DeviceId { get; set; } = "";
    public double Sensitivity { get; set; } = 0.5;   // 0..1
    public double Smoothing { get; set; } = 0.5;     // 0..1
    public double BeatSensitivity { get; set; } = 0.5;
    public AudioConfig Clone() => (AudioConfig)MemberwiseClone();
}

internal sealed class FullscreenConfig
{
    /// <summary>"visualizer" (portada redonda con el visualizador debajo) o "cover" (portada grande).</summary>
    public string Layout { get; set; } = "visualizer";
    /// <summary>"cover" (portada difuminada) o "blackhole" (negro con anillo de luz).</summary>
    public string Background { get; set; } = "cover";
    /// <summary>Índice en FullscreenScene.Styles (0 = igual que el widget).</summary>
    public int Style { get; set; }
    /// <summary>"cover" = colores de la portada; si no, id de tema.</summary>
    public string Colors { get; set; } = "cover";
    public bool Ripples { get; set; } = true;
    public bool BringWidgets { get; set; }
    public List<string> Overlay { get; set; } = new();
    /// <summary>Dónde flota cada widget en la pantalla completa: x, y, ancho y alto en fracciones del monitor.</summary>
    public Dictionary<string, double[]> OverlayPos { get; set; } = new();
    public int Monitor { get; set; }
    public FullscreenConfig Clone()
    {
        var c = (FullscreenConfig)MemberwiseClone();
        c.Overlay = new List<string>(Overlay);
        c.OverlayPos = OverlayPos.ToDictionary(kv => kv.Key, kv => (double[])kv.Value.Clone());
        return c;
    }
}

/// <summary>Entornos: colores, fuerza y si sigue los cambios dentro de una canción.</summary>
internal sealed class EnvConfig
{
    /// <summary>"mood" (los del mundo), "art" (la portada) o "widget" (los del visualizador).</summary>
    public string Colors { get; set; } = "mood";
    /// <summary>0.4 .. 1.8: cuánto empuja la música al mundo.</summary>
    public double Intensity { get; set; } = 1;
    /// <summary>Vuelve a leer la música a mitad de canción, no solo al cambiar de tema.</summary>
    public bool Adapt { get; set; } = true;
    /// <summary>Los estilos viejos (Rejilla, Atardecer…) se cambiaron por los mundos: una sola vez se vuelve a Automático.</summary>
    public bool Migrated { get; set; }
    public EnvConfig Clone() => (EnvConfig)MemberwiseClone();
}

internal sealed class SystemConfig
{
    public bool StartWithWindows { get; set; }
    public int MaxFps { get; set; } = 60;
    public bool PauseWhenCovered { get; set; } = true;
    public bool SaveWhenSilent { get; set; } = true;
    public bool AutoProfiles { get; set; } = true;
}

/// <summary>Una disposición completa guardada con nombre.</summary>
internal sealed class Profile
{
    public string Name { get; set; } = "";
    public List<WidgetConfig> Widgets { get; set; } = new();
    public string Theme { get; set; } = "aurora";
    public double CustomHue { get; set; } = 260;
    public bool MoodSync { get; set; }
    public AudioConfig Audio { get; set; } = new();
    public FullscreenConfig Fullscreen { get; set; } = new();
    /// <summary>Hora "HH:mm" a la que se activa sola ("" = nunca).</summary>
    public string AutoTime { get; set; } = "";
    /// <summary>Nombre del programa que la activa mientras está abierto ("" = ninguno).</summary>
    public string AutoApp { get; set; } = "";
}

internal sealed class AppSettings
{
    public int Version { get; set; } = 2;
    public bool Visible { get; set; } = true;
    public List<WidgetConfig> Widgets { get; set; } = new();
    public string Theme { get; set; } = "aurora";
    public double CustomHue { get; set; } = 260;
    public bool MoodSync { get; set; }
    public AudioConfig Audio { get; set; } = new();
    public FullscreenConfig Fullscreen { get; set; } = new();
    public SystemConfig System { get; set; } = new();
    public EnvConfig Env { get; set; } = new();
    public List<Profile> Profiles { get; set; } = new();
    public string ActiveProfile { get; set; } = "";

    // Campos de la versión 1 (una sola franja). Solo se leen para migrar.
    [JsonPropertyName("X")] public int? OldX { get; set; }
    [JsonPropertyName("Y")] public int? OldY { get; set; }
    [JsonPropertyName("Width")] public int? OldWidth { get; set; }
    [JsonPropertyName("Height")] public int? OldHeight { get; set; }
    [JsonPropertyName("Effect")] public string? OldEffect { get; set; }
    [JsonPropertyName("EdgeGlow")] public bool? OldEdgeGlow { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string FolderPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiVisualizador");

    public static string FilePath => Path.Combine(FolderPath, "settings.json");

    public static AppSettings Load()
    {
        AppSettings? s = null;
        try
        {
            if (File.Exists(FilePath))
                s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions);
        }
        catch
        {
            s = null; // archivo dañado: valores por defecto
        }
        s ??= new AppSettings();
        s.Migrate();
        return s;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch
        {
            // No es crítico si no se puede guardar.
        }
    }

    public WidgetConfig Widget(string id)
    {
        var w = Widgets.FirstOrDefault(x => x.Id == id);
        if (w == null)
        {
            w = new WidgetConfig { Id = id, Order = Widgets.Count == 0 ? 0 : Widgets.Max(x => x.Order) + 1 };
            Widgets.Add(w);
        }
        return w;
    }

    private void Migrate()
    {
        if (OldEffect != null || OldWidth != null)
        {
            if (Widgets.Count == 0)
            {
                var w = Widget(OldEffect ?? "bars");
                w.On = true;
                if (OldWidth is int ow && OldHeight is int oh && ow >= 200 && oh >= 80)
                {
                    w.X = OldX ?? 0;
                    w.Y = OldY ?? 0;
                    w.Width = ow;
                    w.Height = oh;
                }
                if (OldEdgeGlow == true) Widget("glow").On = true;
            }
            Visible = true;
            OldX = OldY = OldWidth = OldHeight = null;
            OldEffect = null;
            OldEdgeGlow = null;
        }

        if (Widgets.Count == 0)
        {
            // Primera vez: barras abajo al centro y la tarjeta de la canción.
            Widget("bars").On = true;
            Widget("nowplaying").On = true;
        }

        Audio ??= new AudioConfig();
        Fullscreen ??= new FullscreenConfig();
        Fullscreen.OverlayPos ??= new Dictionary<string, double[]>();
        Fullscreen.Overlay ??= new List<string>();
        System ??= new SystemConfig();
        Profiles ??= new List<Profile>();
        Version = 2;
    }

    /// <summary>Copia lo visual (no la posición en pantalla del sistema ni los perfiles) a un perfil.</summary>
    public Profile ToProfile(string name) => new()
    {
        Name = name,
        Widgets = Widgets.Select(w => w.Clone()).ToList(),
        Theme = Theme,
        CustomHue = CustomHue,
        MoodSync = MoodSync,
        Audio = Audio.Clone(),
        Fullscreen = Fullscreen.Clone(),
    };

    public void ApplyProfile(Profile p)
    {
        Widgets = p.Widgets.Select(w => w.Clone()).ToList();
        Theme = p.Theme;
        CustomHue = p.CustomHue;
        MoodSync = p.MoodSync;
        Audio = p.Audio.Clone();
        Fullscreen = p.Fullscreen.Clone();
        ActiveProfile = p.Name;
    }

    public static string ExportCode(Profile p) =>
        Convert.ToBase64String(global::System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(p)));

    public static Profile? ImportCode(string code)
    {
        try
        {
            string text = code.Trim();
            if (!text.StartsWith("{"))
                text = global::System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(text));
            var p = JsonSerializer.Deserialize<Profile>(text);
            return p != null && p.Widgets != null ? p : null;
        }
        catch
        {
            return null;
        }
    }
}
