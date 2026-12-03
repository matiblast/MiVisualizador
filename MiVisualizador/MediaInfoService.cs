using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace MiVisualizador;

internal sealed record MediaSnapshot(string Title, string Artist, byte[]? Art, bool IsPlaying);

/// <summary>
/// Lee la canción actual desde los controles multimedia del sistema (SMTC):
/// Spotify, navegadores, reproductor de Windows, etc.
/// </summary>
internal sealed class MediaInfoService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private int _version;
    private bool _disposed;

    /// <summary>Se lanza desde un hilo cualquiera. null = no hay nada sonando.</summary>
    public event Action<MediaSnapshot?>? Changed;

    public MediaSnapshot? Current { get; private set; }

    public void TogglePlayPause() => Run(s => s.TryTogglePlayPauseAsync());
    public void Next() => Run(s => s.TrySkipNextAsync());
    public void Previous() => Run(s => s.TrySkipPreviousAsync());

    private void Run(Func<GlobalSystemMediaTransportControlsSession, Windows.Foundation.IAsyncOperation<bool>> op)
    {
        var s = _session;
        if (s == null) return;
        try { _ = op(s); } catch { }
    }

    public async Task StartAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => HookSession(_manager.GetCurrentSession());
            HookSession(_manager.GetCurrentSession());
        }
        catch
        {
            Publish(null);
        }
    }

    private void HookSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_disposed) return;
        var old = Interlocked.Exchange(ref _session, session);
        if (old != null)
        {
            old.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            old.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        }
        if (session != null)
        {
            session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            session.PlaybackInfoChanged += OnPlaybackInfoChanged;
        }
        _ = RefreshAsync();
    }

    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession s, MediaPropertiesChangedEventArgs e)
        => _ = RefreshAsync();

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession s, PlaybackInfoChangedEventArgs e)
    {
        var cur = Current;
        if (cur == null) { _ = RefreshAsync(); return; }
        bool playing = IsPlaying(s);
        if (playing != cur.IsPlaying) Publish(cur with { IsPlaying = playing });
    }

    private async Task RefreshAsync()
    {
        int version = Interlocked.Increment(ref _version);
        var session = _session;
        if (session == null)
        {
            Publish(null);
            return;
        }

        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            if (props == null || string.IsNullOrWhiteSpace(props.Title))
            {
                if (version == _version) Publish(null);
                return;
            }

            byte[]? art = null;
            if (props.Thumbnail != null)
            {
                try
                {
                    using var ras = await props.Thumbnail.OpenReadAsync();
                    using var stream = ras.AsStreamForRead();
                    using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms);
                    art = ms.Length > 0 ? ms.ToArray() : null;
                }
                catch
                {
                    art = null;
                }
            }

            if (version != _version) return; // llegó otra actualización más nueva
            Publish(new MediaSnapshot(props.Title ?? "", props.Artist ?? "", art, IsPlaying(session)));
        }
        catch
        {
            // La sesión puede desaparecer mientras se lee.
        }
    }

    private static bool IsPlaying(GlobalSystemMediaTransportControlsSession s)
    {
        try
        {
            return s.GetPlaybackInfo()?.PlaybackStatus ==
                   GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch
        {
            return false;
        }
    }

    private void Publish(MediaSnapshot? snap)
    {
        if (_disposed) return;
        Current = snap;
        Changed?.Invoke(snap);
    }

    public void Dispose()
    {
        _disposed = true;
        HookSessionNullSafe();
    }

    private void HookSessionNullSafe()
    {
        var old = Interlocked.Exchange(ref _session, null);
        if (old == null) return;
        try
        {
            old.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            old.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        }
        catch { }
    }
}
