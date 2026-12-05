namespace ClapSlate.Services;

public enum RemoteKind { Volume, Media, Keyboard }

/// <summary>
/// Hardware/remote clap triggers: volume buttons, Bluetooth play/pause (headphones, remotes,
/// media keys). Platform code (Platforms/*) feeds key presses in through <see cref="TryHandle"/>;
/// the slate page listens to <see cref="Triggered"/>. Only active while the slate is on screen
/// and the app is in the foreground.
/// </summary>
public sealed partial class RemoteTriggerService
{
    readonly SettingsService _settings;
    bool _slateVisible, _appActive = true, _platformStarted;
    long _lastFireTicks;

    /// <summary>For platform entry points that are not created by DI (e.g. Android's MainActivity).</summary>
    public static RemoteTriggerService? Instance { get; private set; }

    public RemoteTriggerService(SettingsService settings)
    {
        _settings = settings;
        Instance = this;
        _settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SettingsService.MediaButtonClap) or nameof(SettingsService.VolumeButtonsClap))
                Update();
        };
    }

    /// <summary>Raised on the UI thread.</summary>
    public event EventHandler<RemoteKind>? Triggered;

    bool Listening => _slateVisible && _appActive;

    public void SetSlateVisible(bool visible) { _slateVisible = visible; Update(); }
    public void SetAppActive(bool active) { _appActive = active; Update(); }

    /// <summary>Whether a key of this kind should be swallowed by the app right now.</summary>
    public bool WantsKey(RemoteKind kind) => Listening && kind switch
    {
        RemoteKind.Volume => _settings.VolumeButtonsClap,
        RemoteKind.Media => _settings.MediaButtonClap,
        RemoteKind.Keyboard => true,
        _ => false,
    };

    /// <summary>Returns true if the key was consumed. Fires at most once per 400 ms (debounces duplicate routes).</summary>
    public bool TryHandle(RemoteKind kind)
    {
        if (!WantsKey(kind)) return false;
        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastFireTicks) < 400) return true;
        Interlocked.Exchange(ref _lastFireTicks, now);
        MainThread.BeginInvokeOnMainThread(() => Triggered?.Invoke(this, kind));
        return true;
    }

    void Update()
    {
        bool want = Listening && _settings.MediaButtonClap;
        if (want == _platformStarted) return;
        _platformStarted = want;
        try
        {
            if (want) StartMediaSession(); else StopMediaSession();
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Media session failed: {ex}"); }
    }

    /// <summary>Platform hook: claim the system's media-button routing (Bluetooth AVRCP etc.).</summary>
    partial void StartMediaSession();
    partial void StopMediaSession();
}
