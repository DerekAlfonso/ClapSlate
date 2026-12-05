using ClapSlate.Core;

namespace ClapSlate.Services;

public enum StripeStyle { Classic, ColorBars, RedWhite, YellowBlack }

public enum KeepScreenMode { Off, WhileSlating, Always }

public enum OrientationLock { RotateFreely, Landscape, Portrait }

public enum ClapperLayout
{
    /// <summary>Board plus a CLAP button.</summary>
    Standard,
    /// <summary>Pressing CLAP widens the clapper over the button area until the next tap.</summary>
    ExpandAfterClap,
    /// <summary>Clapper always fills the screen; tap the top stick to clap.</summary>
    FullScreen,
}

/// <summary>
/// User preferences plus the current slate values, persisted with MAUI Preferences
/// (survive app restarts). Bound directly by the Settings page.
/// </summary>
public sealed class SettingsService : ObservableObject
{
    readonly IPreferences _p;
    bool _slateVisible;

    public SettingsService(IPreferences preferences)
    {
        _p = preferences;
        _countdownSeconds = _p.Get(nameof(CountdownSeconds), 3);
        _soundEnabled = _p.Get(nameof(SoundEnabled), true);
        _countdownBeeps = _p.Get(nameof(CountdownBeeps), true);
        _audioLeadMs = _p.Get(nameof(AudioLeadMs), 0);
        _stripeStyleIndex = _p.Get(nameof(StripeStyleIndex), 0);
        _flashColorIndex = _p.Get(nameof(FlashColorIndex), 0);
        _keepScreenIndex = _p.Get(nameof(KeepScreenIndex), (int)KeepScreenMode.WhileSlating);
        _clearNotesAfterTake = _p.Get(nameof(ClearNotesAfterTake), false);
        _timeFormatIndex = _p.Get(nameof(TimeFormatIndex), 0);
        _timecodeModeIndex = _p.Get(nameof(TimecodeModeIndex), 0);
        _gtcShowHours = _p.Get(nameof(GtcShowHours), false);
        _clockRunsAfterClap = _p.Get(nameof(ClockRunsAfterClap), false);
        _volumeButtonsClap = _p.Get(nameof(VolumeButtonsClap), false);
        _mediaButtonClap = _p.Get(nameof(MediaButtonClap), false);
        _orientationIndex = _p.Get(nameof(OrientationIndex), 0);
        _clapperLayoutIndex = _p.Get(nameof(ClapperLayoutIndex), 1); // default: Expand after clap
        SlateFormat.DisplayUse24Hour = Use24Hour;
    }

    public const int MaxCountdown = 60;

    public IReadOnlyList<string> StripeStyleNames { get; } =
        ["Classic (black / white)", "Color bars", "Red / white", "Yellow / black"];

    public static readonly (string Name, Color Color)[] FlashColors =
    [
        ("White", Colors.White), ("Red", Color.FromArgb("#FF2D2D")), ("Green", Color.FromArgb("#2BFF5A")),
        ("Blue", Color.FromArgb("#2D7BFF")), ("Yellow", Color.FromArgb("#FFE52D")), ("Magenta", Color.FromArgb("#FF2DDC")),
    ];

    public IReadOnlyList<string> FlashColorNames { get; } = FlashColors.Select(c => c.Name).ToList();

    public IReadOnlyList<string> TimeFormatNames { get; } = ["24-hour  (17:45:07.250)", "12-hour  (05:45:07.250 PM)"];

    public IReadOnlyList<string> KeepScreenNames { get; } = ["Off (normal sleep)", "While on the slate", "Always"];

    public IReadOnlyList<string> OrientationNames { get; } = ["Rotate freely", "Lock to landscape", "Lock to portrait"];

    public IReadOnlyList<string> ClapperLayoutNames { get; } =
        ["Always show CLAP button", "Expand after clap", "Full screen - No CLAP button, tap clapper"];

    /// <summary>Orientation locking only means something on phones/tablets.</summary>
    public bool SupportsOrientationLock => DeviceInfo.Current.Platform == DevicePlatform.Android;

    int _orientationIndex;
    public int OrientationIndex
    {
        get => _orientationIndex;
        set { if (value >= 0 && SetProperty(ref _orientationIndex, value)) { Save(value); ApplyOrientation(); } }
    }
    public OrientationLock Orientation => (OrientationLock)Math.Clamp(_orientationIndex, 0, 2);

    int _clapperLayoutIndex;
    public int ClapperLayoutIndex
    {
        get => _clapperLayoutIndex;
        set { if (value >= 0 && SetProperty(ref _clapperLayoutIndex, value)) { Save(value); OnPropertyChanged(nameof(ClapperLayout)); } }
    }
    public ClapperLayout ClapperLayout => (ClapperLayout)Math.Clamp(_clapperLayoutIndex, 0, 2);

    /// <summary>Applies the orientation lock to the app (Android). Called on start, resume and change.</summary>
    public void ApplyOrientation()
    {
#if ANDROID
        try
        {
            if (Platform.CurrentActivity is { } activity)
                activity.RequestedOrientation = Orientation switch
                {
                    // "Sensor" variants still allow the 180° flip, handy when the phone is rig-mounted.
                    OrientationLock.Landscape => Android.Content.PM.ScreenOrientation.SensorLandscape,
                    OrientationLock.Portrait => Android.Content.PM.ScreenOrientation.SensorPortrait,
                    _ => Android.Content.PM.ScreenOrientation.Unspecified,
                };
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Orientation lock failed: {ex}"); }
#endif
    }

    int _countdownSeconds;
    public int CountdownSeconds
    {
        get => _countdownSeconds;
        set { if (SetProperty(ref _countdownSeconds, Math.Clamp(value, 0, MaxCountdown))) Save(_countdownSeconds); OnPropertyChanged(nameof(CountdownText)); }
    }
    public string CountdownText => _countdownSeconds == 0 ? "Off" : $"{_countdownSeconds} s";

    bool _soundEnabled;
    public bool SoundEnabled { get => _soundEnabled; set { if (SetProperty(ref _soundEnabled, value)) Save(value); } }

    bool _countdownBeeps;
    public bool CountdownBeeps { get => _countdownBeeps; set { if (SetProperty(ref _countdownBeeps, value)) Save(value); } }

    int _audioLeadMs;
    /// <summary>Start the clap sound this many ms before the sticks visibly close (compensates device audio latency).</summary>
    public int AudioLeadMs { get => _audioLeadMs; set { if (SetProperty(ref _audioLeadMs, Math.Clamp(value, 0, 500))) Save(_audioLeadMs); } }

    int _stripeStyleIndex;
    public int StripeStyleIndex { get => _stripeStyleIndex; set { if (value >= 0 && SetProperty(ref _stripeStyleIndex, value)) Save(value); } }
    public StripeStyle StripeStyle => (StripeStyle)Math.Clamp(_stripeStyleIndex, 0, 3);

    int _flashColorIndex;
    public int FlashColorIndex { get => _flashColorIndex; set { if (value >= 0 && SetProperty(ref _flashColorIndex, value)) Save(value); } }
    public Color FlashColor => FlashColors[Math.Clamp(_flashColorIndex, 0, FlashColors.Length - 1)].Color;

    int _timeFormatIndex;
    public int TimeFormatIndex
    {
        get => _timeFormatIndex;
        set
        {
            if (value < 0 || !SetProperty(ref _timeFormatIndex, value)) return;
            Save(value);
            SlateFormat.DisplayUse24Hour = Use24Hour;
            OnPropertyChanged(nameof(Use24Hour));
        }
    }
    public bool Use24Hour => _timeFormatIndex == 0;

    bool _clockRunsAfterClap;
    /// <summary>Off (default): after the clap the slate freezes the time and timecode on the clap instant.
    /// On: they keep running while the slate is held (the take still logs the clap instant).</summary>
    public bool ClockRunsAfterClap { get => _clockRunsAfterClap; set { if (SetProperty(ref _clockRunsAfterClap, value)) Save(value); } }

    // ---- Timecode ----
    public IReadOnlyList<string> TimecodeModeNames { get; } = ["RTC (running, time of day)", "GTC (generated, from 00:00:00:00)"];

    int _timecodeModeIndex;
    /// <summary>0 = RTC: time-of-day timecode. 1 = GTC: counts up from 00:00:00:00 since <see cref="GtcStartUtc"/>.</summary>
    public int TimecodeModeIndex
    {
        get => _timecodeModeIndex;
        set
        {
            if (value < 0 || !SetProperty(ref _timecodeModeIndex, value)) return;
            Save(value);
            OnPropertyChanged(nameof(UseGtc));
        }
    }
    public bool UseGtc => _timecodeModeIndex == 1;

    bool _gtcShowHours;
    /// <summary>GTC as HH:MM:SS:FF; off (default) shows MM:SS:FF.</summary>
    public bool GtcShowHours { get => _gtcShowHours; set { if (SetProperty(ref _gtcShowHours, value)) Save(value); } }

    // GTC clock, persisted so it survives restarts (and keeps counting while the app is closed when running).
    // Paused: it reads GtcPausedElapsed. Running: it reads (now - GtcRunStartUtc), where the run start is backdated
    // by the time already counted. It starts paused at 00:00:00:00.

    /// <summary>Raised (as a property name) when GTC is started, paused or reset.</summary>
    public const string GtcStateChanged = "GtcState";

    public bool GtcRunning => _p.Get("GtcRunning", false);

    /// <summary>GTC's elapsed time at <paramref name="utcNow"/>.</summary>
    public TimeSpan GtcElapsedAt(DateTime utcNow)
    {
        var elapsed = GtcRunning
            ? utcNow - new DateTime(_p.Get("GtcRunStartUtc", utcNow.Ticks), DateTimeKind.Utc)
            : TimeSpan.FromTicks(_p.Get("GtcPausedElapsed", 0L));
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Run GTC from its current value, starting at <paramref name="utcAt"/> (e.g. the instant of a clap).</summary>
    public void PlayGtc(DateTime utcAt)
    {
        if (GtcRunning) return;
        _p.Set("GtcRunStartUtc", (utcAt - GtcElapsedAt(utcAt)).Ticks);
        _p.Set("GtcRunning", true);
        OnPropertyChanged(GtcStateChanged);
    }

    public void PauseGtc(DateTime utcAt)
    {
        if (!GtcRunning) return;
        _p.Set("GtcPausedElapsed", GtcElapsedAt(utcAt).Ticks);
        _p.Set("GtcRunning", false);
        OnPropertyChanged(GtcStateChanged);
    }

    /// <summary>Back to 00:00:00:00, keeping whether it is running or paused.</summary>
    public void ResetGtc(DateTime utcAt)
    {
        _p.Set("GtcPausedElapsed", 0L);
        _p.Set("GtcRunStartUtc", utcAt.Ticks);
        OnPropertyChanged(GtcStateChanged);
    }

    int _keepScreenIndex;
    public int KeepScreenIndex
    {
        get => _keepScreenIndex;
        set { if (value >= 0 && SetProperty(ref _keepScreenIndex, value)) { Save(value); ApplyKeepScreenOn(); } }
    }
    public KeepScreenMode KeepScreen => (KeepScreenMode)Math.Clamp(_keepScreenIndex, 0, 2);

    bool _clearNotesAfterTake;
    public bool ClearNotesAfterTake { get => _clearNotesAfterTake; set { if (SetProperty(ref _clearNotesAfterTake, value)) Save(value); } }

    bool _volumeButtonsClap;
    /// <summary>Phone volume buttons (and Bluetooth shutter remotes, which send volume-up) trigger the clap.</summary>
    public bool VolumeButtonsClap { get => _volumeButtonsClap; set { if (SetProperty(ref _volumeButtonsClap, value)) Save(value); } }

    bool _mediaButtonClap;
    /// <summary>Play/pause from Bluetooth headphones, remotes or keyboards triggers the clap.</summary>
    public bool MediaButtonClap { get => _mediaButtonClap; set { if (SetProperty(ref _mediaButtonClap, value)) Save(value); } }

    /// <summary>Called by the slate page when it appears/disappears, and by the app on start.</summary>
    public void SetSlateVisible(bool visible)
    {
        _slateVisible = visible;
        ApplyKeepScreenOn();
    }

    public void ApplyKeepScreenOn()
    {
        try
        {
            DeviceDisplay.Current.KeepScreenOn = KeepScreen switch
            {
                KeepScreenMode.Always => true,
                KeepScreenMode.WhileSlating => _slateVisible,
                _ => false,
            };
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"KeepScreenOn failed: {ex}"); }
    }

    // ---- Current slate values (restored on next launch) ----
    /// <summary>TIME box: true = timecode large and time of day small; false = the reverse.</summary>
    public bool TimecodePrimary { get => _p.Get(nameof(TimecodePrimary), false); set => _p.Set(nameof(TimecodePrimary), value); }

    /// <summary>
    /// Share of the board's middle height (SCENE/SHOT/TAKE row + DATE/TIME/FPS row) given to the numbers row,
    /// set by dragging the line between them. Saved separately for portrait and landscape; null = not set
    /// (the slate then uses its default: 2/3, or 1/2 on a landscape phone where the board is short).
    /// </summary>
    public double? GetBoardSplit(bool landscape) =>
        _p.ContainsKey(BoardSplitKey(landscape)) ? _p.Get(BoardSplitKey(landscape), 0.0) : null;

    public void SetBoardSplit(bool landscape, double split) => _p.Set(BoardSplitKey(landscape), split);

    static string BoardSplitKey(bool landscape) => landscape ? "BoardSplitLandscape" : "BoardSplitPortrait";

    /// <summary>
    /// Share of the board below the SHOW row given to the NOTES row, set by dragging the line above NOTES.
    /// Saved separately for portrait and landscape; null = not set (the slate's default, one line of notes).
    /// </summary>
    public double? GetBoardNotes(bool landscape) =>
        _p.ContainsKey(BoardNotesKey(landscape)) ? _p.Get(BoardNotesKey(landscape), 0.0) : null;

    public void SetBoardNotes(bool landscape, double share) => _p.Set(BoardNotesKey(landscape), share);

    static string BoardNotesKey(bool landscape) => landscape ? "BoardNotesLandscape" : "BoardNotesPortrait";

    /// <summary>Settings → Reset: back to the default row heights in both orientations (the slate re-lays out on the change).</summary>
    public void ResetBoardSplit()
    {
        _p.Remove(BoardSplitKey(true));
        _p.Remove(BoardSplitKey(false));
        _p.Remove(BoardNotesKey(true));
        _p.Remove(BoardNotesKey(false));
        OnPropertyChanged(BoardSplitChanged);
    }

    public const string BoardSplitChanged = "BoardSplit";

    public string ShowTitle { get => _p.Get(nameof(ShowTitle), ""); set => _p.Set(nameof(ShowTitle), value); }
    public string Scene { get => _p.Get(nameof(Scene), "1"); set => _p.Set(nameof(Scene), value); }
    public string Shot { get => _p.Get(nameof(Shot), "1"); set => _p.Set(nameof(Shot), value); }
    public int Take { get => _p.Get(nameof(Take), 1); set => _p.Set(nameof(Take), value); }
    public double Fps { get => _p.Get(nameof(Fps), 24.0); set => _p.Set(nameof(Fps), value); }
    public string Notes { get => _p.Get(nameof(Notes), ""); set => _p.Set(nameof(Notes), value); }

    void Save<T>(T value, [System.Runtime.CompilerServices.CallerMemberName] string key = "") => _p.Set(key, value);
}
