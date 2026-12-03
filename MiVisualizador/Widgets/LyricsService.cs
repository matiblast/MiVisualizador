using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiVisualizador.Widgets;

/// <summary>
/// Busca la letra de la canción actual en LRCLIB (lrclib.net: gratis, sin clave) y la guarda en caché
/// en %APPDATA%\MiVisualizador\lyrics para no volver a pedirla.
/// </summary>
internal static class LyricsService
{
    public enum State { None, Loading, Found, NotFound, Instrumental, Offline }

    public sealed record Line(double Time, string Text);

    public sealed class Result
    {
        public State State { get; init; }
        public IReadOnlyList<Line> Lines { get; init; } = Array.Empty<Line>();
        /// <summary>true si las líneas tienen tiempos reales; false si es letra sin sincronizar.</summary>
        public bool Synced { get; init; }
    }

    private static readonly HttpClient Http = CreateClient();
    private static readonly Regex LrcLine = new(@"^\[(\d+):(\d+(?:[.:]\d+)?)\](.*)$", RegexOptions.Compiled);
    private static readonly object Gate = new();
    private static string _key = "";
    private static Result _current = new() { State = State.None };

    private static string CacheDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiVisualizador", "lyrics");

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("MiVisualizador/1.0");
        return c;
    }

    /// <summary>Letra de esta canción; la primera vez devuelve Loading y la busca en segundo plano.</summary>
    public static Result For(string title, string artist, double duration)
    {
        if (string.IsNullOrWhiteSpace(title)) return new Result { State = State.None };
        string key = title.Trim() + "\u0001" + artist.Trim();
        lock (Gate)
        {
            if (key == _key) return _current;
            _key = key;
            _current = new Result { State = State.Loading };
        }
        _ = LoadAsync(key, title.Trim(), artist.Trim(), duration);
        return new Result { State = State.Loading };
    }

    private static void Publish(string key, Result r)
    {
        lock (Gate)
        {
            if (key == _key) _current = r;
        }
    }

    private static async Task LoadAsync(string key, string title, string artist, double duration)
    {
        string cacheFile = Path.Combine(CacheDir, Hash(key) + ".json");
        try
        {
            if (File.Exists(cacheFile))
            {
                var cached = Parse(JsonDocument.Parse(await File.ReadAllTextAsync(cacheFile)).RootElement);
                if (cached != null) { Publish(key, cached); return; }
            }
        }
        catch { /* caché dañada: se vuelve a pedir */ }

        try
        {
            JsonElement? hit = null;
            string q = $"track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}";
            if (duration > 1)
                hit = await GetJson($"https://lrclib.net/api/get?{q}&duration={Math.Round(duration).ToString(CultureInfo.InvariantCulture)}");
            if (hit == null)
            {
                var list = await GetJson($"https://lrclib.net/api/search?{q}");
                if (list is { ValueKind: JsonValueKind.Array } arr)
                {
                    // Prefiere una con tiempos y con duración parecida.
                    hit = arr.EnumerateArray()
                        .OrderByDescending(e => e.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String)
                        .ThenBy(e => duration > 1 && e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number
                            ? Math.Abs(d.GetDouble() - duration) : 0)
                        .Cast<JsonElement?>()
                        .FirstOrDefault();
                }
            }

            if (hit == null)
            {
                Publish(key, new Result { State = State.NotFound });
                return;
            }

            var result = Parse(hit.Value) ?? new Result { State = State.NotFound };
            Publish(key, result);
            try
            {
                Directory.CreateDirectory(CacheDir);
                await File.WriteAllTextAsync(cacheFile, hit.Value.GetRawText());
            }
            catch { /* sin caché no pasa nada */ }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Publish(key, new Result { State = State.Offline });
            lock (Gate) { if (_key == key) _key = ""; } // reintenta cuando vuelva a pedirse
        }
        catch
        {
            Publish(key, new Result { State = State.NotFound });
        }
    }

    private static async Task<JsonElement?> GetJson(string url)
    {
        using var resp = await Http.GetAsync(url);
        if (!resp.IsSuccessStatusCode) return null;
        var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private static Result? Parse(JsonElement e)
    {
        if (e.TryGetProperty("instrumental", out var ins) && ins.ValueKind == JsonValueKind.True)
            return new Result { State = State.Instrumental };

        if (e.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(s.GetString()))
        {
            var lines = new List<Line>();
            foreach (var raw in s.GetString()!.Split('\n'))
            {
                var m = LrcLine.Match(raw.Trim());
                if (!m.Success) continue;
                double t = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60
                           + double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture);
                lines.Add(new Line(t, m.Groups[3].Value.Trim()));
            }
            lines.Sort((a, b) => a.Time.CompareTo(b.Time));
            if (lines.Count > 0) return new Result { State = State.Found, Lines = lines, Synced = true };
        }

        if (e.TryGetProperty("plainLyrics", out var p) && p.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.GetString()))
        {
            var lines = p.GetString()!.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
                .Select(l => new Line(0, l)).ToList();
            if (lines.Count > 0) return new Result { State = State.Found, Lines = lines, Synced = false };
        }
        return null;
    }

    private static string Hash(string s) =>
        Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(s.ToLowerInvariant())))[..16];
}
