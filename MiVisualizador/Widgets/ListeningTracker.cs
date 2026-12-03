using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace MiVisualizador.Widgets;

/// <summary>
/// Cuenta cuánto se escucha cada día (y de qué artistas) mientras algo suena,
/// y lo guarda en %APPDATA%\MiVisualizador\listening.json.
/// </summary>
internal static class ListeningTracker
{
    internal sealed class Day
    {
        public double Seconds { get; set; }
        public int Songs { get; set; }
        public Dictionary<string, double> Artists { get; set; } = new();
    }

    internal sealed class Data
    {
        public Dictionary<string, Day> Days { get; set; } = new();
    }

    private const int KeepDays = 120;
    private static readonly object Gate = new();
    private static Data _data = new();
    private static Timer? _timer;
    private static int _started;
    private static string _lastSong = "";
    private static DateTime _lastTick;
    private static DateTime _lastSave;
    private static bool _dirty;

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiVisualizador", "listening.json");

    public static void EnsureStarted()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1) return;
        MediaControl.EnsureStarted();
        Load();
        _lastTick = DateTime.Now;
        _timer = new Timer(_ => Tick(), null, 1000, 1000);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Save();
    }

    private static string Key(DateTime d) => d.ToString("yyyy-MM-dd");

    private static void Tick()
    {
        var now = DateTime.Now;
        double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, 5); // un salto grande = equipo suspendido
        _lastTick = now;
        if (!MediaControl.IsPlaying) { SaveIfNeeded(now); return; }

        var (title, artist) = MediaControl.Song;
        lock (Gate)
        {
            string k = Key(now);
            if (!_data.Days.TryGetValue(k, out var day)) _data.Days[k] = day = new Day();
            day.Seconds += dt;
            if (!string.IsNullOrWhiteSpace(artist))
            {
                day.Artists.TryGetValue(artist, out double a);
                day.Artists[artist] = a + dt;
            }
            string song = title + "\u0001" + artist;
            if (title.Length > 0 && song != _lastSong)
            {
                _lastSong = song;
                day.Songs++;
            }
            _dirty = true;
        }
        SaveIfNeeded(now);
    }

    private static void SaveIfNeeded(DateTime now)
    {
        if (_dirty && (now - _lastSave).TotalSeconds >= 30) Save();
    }

    private static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                _data = JsonSerializer.Deserialize<Data>(File.ReadAllText(FilePath)) ?? new Data();
        }
        catch
        {
            _data = new Data(); // archivo dañado: se empieza de cero
        }
    }

    public static void Save()
    {
        try
        {
            string json;
            lock (Gate)
            {
                string oldest = Key(DateTime.Today.AddDays(-KeepDays));
                foreach (var k in _data.Days.Keys.Where(k => string.CompareOrdinal(k, oldest) < 0).ToList())
                    _data.Days.Remove(k);
                json = JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true });
                _dirty = false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, overwrite: true);
            _lastSave = DateTime.Now;
        }
        catch
        {
            // No es crítico.
        }
    }

    // ---- Consultas para el widget ----

    public sealed record Summary(
        double TodaySeconds, int TodaySongs, double WeekSeconds, int Streak,
        double[] WeekDays, IReadOnlyList<(string Artist, double Seconds)> TopArtists);

    /// <summary>Hoy, la semana actual (desde el lunes), la racha de días y los artistas más escuchados de la semana.</summary>
    public static Summary Summarize()
    {
        lock (Gate)
        {
            var today = DateTime.Today;
            int fromMonday = ((int)today.DayOfWeek + 6) % 7;
            var monday = today.AddDays(-fromMonday);

            var week = new double[7];
            var artists = new Dictionary<string, double>();
            for (int i = 0; i < 7; i++)
            {
                if (!_data.Days.TryGetValue(Key(monday.AddDays(i)), out var d)) continue;
                week[i] = d.Seconds;
                foreach (var (name, sec) in d.Artists)
                {
                    artists.TryGetValue(name, out double a);
                    artists[name] = a + sec;
                }
            }

            _data.Days.TryGetValue(Key(today), out var t);

            // Racha: días seguidos con al menos un minuto. Si hoy todavía no, cuenta desde ayer.
            int streak = 0;
            var cursor = (t?.Seconds ?? 0) >= 60 ? today : today.AddDays(-1);
            while (_data.Days.TryGetValue(Key(cursor), out var d) && d.Seconds >= 60)
            {
                streak++;
                cursor = cursor.AddDays(-1);
            }

            var top = artists.OrderByDescending(a => a.Value).Take(3).Select(a => (a.Key, a.Value)).ToList();
            return new Summary(t?.Seconds ?? 0, t?.Songs ?? 0, week.Sum(), streak, week, top);
        }
    }

    public static string Minutes(double seconds)
    {
        int m = (int)(seconds / 60);
        return m < 60 ? $"{m} min" : $"{m / 60} h {m % 60:00} min";
    }
}
