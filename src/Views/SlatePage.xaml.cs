using System.ComponentModel;
using System.Diagnostics;
using ClapSlate.Controls;
using ClapSlate.Services;

namespace ClapSlate.Views;

public partial class SlatePage : ContentPage
{
    const uint CloseMs = 90;   // stick travel time when it slams shut
    const uint OpenMs = 260;

    readonly SlateViewModel _vm;
    readonly SoundService _sound;
    readonly RemoteTriggerService _remote;
    readonly StripeDrawable _topDrawable = new() { LeanRight = true };
    readonly StripeDrawable _bottomDrawable = new() { LeanRight = false, ShowHinge = true };
    IDispatcherTimer? _clock;
    CancellationTokenSource? _countdownCts;
    double _openAngle = -12;
    bool? _isLandscape;
    bool _busy; // a clap sequence is running

    public SlatePage(SlateViewModel vm, SoundService sound, RemoteTriggerService remote)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _sound = sound;
        _remote = remote;

        TopStick.Drawable = _topDrawable;
        BottomStick.Drawable = _bottomDrawable;
        TopStick.Rotation = _openAngle;

        _vm.Settings.PropertyChanged += OnSettingChanged;
        _vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SlateViewModel.State)) LayoutForSize(); };
        _remote.Triggered += OnRemoteTriggered;
        ApplyStripeStyle();
        SizeChanged += (_, _) => LayoutForSize();
        Board.SizeChanged += (_, _) => SizeBoardText();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ApplyStripeStyle();
        _sound.Preload();
        _vm.Settings.SetSlateVisible(true);
        _remote.SetSlateVisible(true);
        if (_vm.Settings.MediaButtonClap) _sound.PlaySilence(); // become the app that receives Bluetooth play/pause

        _clock ??= CreateClock();
        _clock.Start();
        LayoutForSize(); // after the clock starts: full-screen mode keys off "visible"
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _clock?.Stop();
        _vm.Settings.SetSlateVisible(false);
        _remote.SetSlateVisible(false);
        SetImmersive(false);
    }

    IDispatcherTimer CreateClock()
    {
        var timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(16); // ~60 Hz so milliseconds visibly run
        timer.Tick += (_, _) => _vm.Tick(DateTime.Now);
        return timer;
    }

    void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsService.StripeStyleIndex): ApplyStripeStyle(); break;
            case nameof(SettingsService.TimeFormatIndex): SizeBoardText(); _vm.Tick(DateTime.Now); break;
            case nameof(SettingsService.ClapperLayoutIndex): LayoutForSize(); break;
        }
    }

    void ApplyStripeStyle()
    {
        _topDrawable.Style = _bottomDrawable.Style = _vm.Settings.StripeStyle;
        TopStick.Invalidate();
        BottomStick.Invalidate();
    }

    // ---------------- Layout ----------------

    ClapperLayout Mode => _vm.Settings.ClapperLayout;

    /// <summary>
    /// Whether the controls are hidden so the clapper spans the full width:
    /// always in full-screen mode; in expand mode from pressing CLAP until the next tap.
    /// </summary>
    bool ControlsHidden => Mode switch
    {
        ClapperLayout.FullScreen => true,
        ClapperLayout.ExpandAfterClap => _busy || !_vm.IsReady,
        _ => false,
    };

    /// <summary>Landscape: controls in a right-hand column. Portrait: controls underneath.</summary>
    void LayoutForSize()
    {
        double w = Width, h = Height;
        if (w <= 0 || h <= 0) return;
        bool landscape = w > h;
        bool hidden = ControlsHidden;
        bool full = Mode == ClapperLayout.FullScreen;

        if (_isLandscape != landscape)
        {
            _isLandscape = landscape;
            ArrangeControls(landscape);
        }

        // Tab bar: hidden on landscape phones (more board) and always in full-screen mode.
        bool compact = landscape && DeviceInfo.Current.Idiom == DeviceIdiom.Phone;
        Shell.SetTabBarIsVisible(this, !(compact || full));
        NavButtons.IsVisible = compact && !full;
        CornerNav.IsVisible = full;
        ControlsPanel.IsVisible = !hidden;
        SetImmersive(full && IsVisibleOnScreen);

        int span = landscape && !hidden ? 1 : 2;
        Grid.SetColumnSpan(StickArea, span);
        Grid.SetColumnSpan(Board, span);
        Grid.SetColumnSpan(CountdownOverlay, span);
        if (landscape) ControlsPanel.WidthRequest = Math.Clamp(w * 0.2, 170, 260);

        // Stick thickness and how far the top stick swings open, kept small enough on short
        // (landscape phone) screens that the board keeps most of the height.
        double stickH = landscape ? Math.Clamp(h * 0.075, 20, 54) : Math.Clamp(w * 0.07, 22, 54);
        TopStick.HeightRequest = BottomStick.HeightRequest = stickH;

        double stickLen = span == 1 ? w - ControlsPanel.WidthRequest - 36 : w - 24;
        double maxRise = Math.Max(24, h * (landscape ? 0.11 : 0.09));
        double angle = Math.Min(16, Math.Asin(Math.Min(1, maxRise / Math.Max(1, stickLen))) * 180 / Math.PI);
        _openAngle = -angle;
        // In full-screen mode the Log/Settings row sits above the stick's highest point.
        RiseSpacer.HeightRequest = stickLen * Math.Sin(angle * Math.PI / 180) + 2 + (full ? 36 : 0);
        if (_vm.IsReady && !_busy) TopStick.Rotation = _openAngle;
    }

    bool IsVisibleOnScreen => _clock?.IsRunning == true;

    void ArrangeControls(bool landscape)
    {
        if (landscape)
        {
            Grid.SetRow(ControlsPanel, 0);
            Grid.SetRowSpan(ControlsPanel, 2);
            Grid.SetColumn(ControlsPanel, 1);
            Grid.SetColumnSpan(ControlsPanel, 1);
            Root.RowSpacing = 6;

            ReadyPanel.ColumnDefinitions = new ColumnDefinitionCollection(new ColumnDefinition(GridLength.Star));
            ReadyPanel.RowDefinitions = new RowDefinitionCollection(new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star));
            Grid.SetRow(CountdownBox, 0); Grid.SetColumn(CountdownBox, 0);
            Grid.SetRow(ClapButton, 1); Grid.SetColumn(ClapButton, 0);

            // Narrow side column: stack each instruction over its result.
            HintTake.Text = "\n→ next take\n\n"; HintShot.Text = "\n→ next shot\n\n"; HintScene.Text = "\n→ next scene";
        }
        else
        {
            Grid.SetRow(ControlsPanel, 2);
            Grid.SetRowSpan(ControlsPanel, 1);
            Grid.SetColumn(ControlsPanel, 0);
            Grid.SetColumnSpan(ControlsPanel, 2);
            ControlsPanel.WidthRequest = -1;
            Root.RowSpacing = 8;

            ReadyPanel.RowDefinitions = new RowDefinitionCollection(new RowDefinition(GridLength.Auto));
            ReadyPanel.ColumnDefinitions = new ColumnDefinitionCollection(new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star));
            Grid.SetRow(CountdownBox, 0); Grid.SetColumn(CountdownBox, 0);
            Grid.SetRow(ClapButton, 0); Grid.SetColumn(ClapButton, 1);

            HintTake.Text = " → next take\n"; HintShot.Text = " → next shot\n"; HintScene.Text = " → next scene";
        }
    }

    bool _immersive;

    /// <summary>Android: hide the status and navigation bars in full-screen mode (swipe from an edge to peek).</summary>
    void SetImmersive(bool on)
    {
        if (_immersive == on) return;
        _immersive = on;
#if ANDROID
        try
        {
            if (Platform.CurrentActivity?.Window is not { } window) return;
            if (AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars) return;
            if (on)
            {
                bars.SystemBarsBehavior = AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
                bars.Hide(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars());
            }
            else
            {
                bars.Show(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars());
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Immersive mode failed: {ex}"); }
#endif
    }

    /// <summary>Size every piece of board text from the board's actual cell sizes.</summary>
    void SizeBoardText()
    {
        double bw = Board.Width, bh = Board.Height;
        if (bw <= 0 || bh <= 0) return;

        const double rowUnits = 0.75 + 2 + 1 + 0.75;  // matches the board's RowDefinitions
        double cellW = bw / 3;
        double numbersRowH = bh * 2 / rowUnits;
        double infoRowH = bh * 1 / rowUnits;
        double thinRowH = bh * 0.75 / rowUnits;

        double caption = Math.Clamp(Math.Min(infoRowH * 0.16, cellW * 0.06), 9, 18);
        double number = Math.Clamp(Math.Min(cellW * 0.36, (numbersRowH - caption * 1.6) * 0.72), 22, 180);

        // Monospace time must fit its cell: ~0.62 em per character.
        int timeChars = _vm.Settings.TimecodePrimary ? 11 : _vm.Settings.Use24Hour ? 12 : 15;
        // Height budget for the TIME box: caption + large line + small line (0.6 × large) + padding.
        // On very short boards (e.g. full-screen on a landscape phone) drop the small line instead of clipping it.
        double avail = infoRowH - caption * 1.5 - 12;
        bool showSub = avail / 2.05 >= 11;
        SubTimeLabel.IsVisible = showSub;
        double info = Math.Clamp(Math.Min((cellW - 20) * 0.92 / (0.62 * timeChars), showSub ? avail / 2.05 : avail / 1.3), 11, 52);
        double thin = Math.Clamp(thinRowH * 0.42, 12, 36);

        Resources["CaptionFontSize"] = caption;
        Resources["NumberFontSize"] = number;
        Resources["InfoFontSize"] = info;
        Resources["SubInfoFontSize"] = Math.Max(9, info * 0.6);
        Resources["ShowFontSize"] = thin;
        Resources["NotesFontSize"] = Math.Max(12, thin * 0.9);
        Resources["CountdownFontSize"] = Math.Clamp(Math.Min(bh * 0.6, bw * 0.35), 60, 420);
    }

    /// <summary>Tap the TIME box: swap which of time of day / timecode is shown large.</summary>
    void OnTimeTapped(object? sender, TappedEventArgs e)
    {
        _vm.SwapTimeDisplay();
        SizeBoardText();
    }

    void OnGoLog(object? sender, EventArgs e) => _ = Shell.Current.GoToAsync("//log");
    void OnGoSettings(object? sender, EventArgs e) => _ = Shell.Current.GoToAsync("//settings");

    // ---------------- Countdown & clap ----------------

    void OnCountdownMinus(object? sender, EventArgs e) => _vm.Settings.CountdownSeconds--;
    void OnCountdownPlus(object? sender, EventArgs e) => _vm.Settings.CountdownSeconds++;

    void OnClapClicked(object? sender, EventArgs e) => _ = StartClapAsync();

    /// <summary>
    /// Volume button / Bluetooth play-pause. Ready: clap. Counting down: cancel.
    /// Holding after a clap: advance to the next take and clap again (one press per take).
    /// </summary>
    async void OnRemoteTriggered(object? sender, RemoteKind kind)
    {
        if (!IsLoaded) return;
        switch (_vm.State)
        {
            case SlateState.Ready:
                await StartClapAsync();
                break;
            case SlateState.Counting when _countdownCts is not null:
                _countdownCts.Cancel();
                break;
            case SlateState.Holding:
                await StartClapAsync(advanceTake: true);
                break;
        }
    }

    /// <summary>Tapping the clapper does the same as the CLAP button. Tap again during the countdown to cancel.</summary>
    void OnStickTapped(object? sender, TappedEventArgs e)
    {
        if (_vm.IsReady) _ = StartClapAsync();
        else if (_vm.IsCounting) _countdownCts?.Cancel();
    }

    async Task StartClapAsync(bool advanceTake = false)
    {
        if (_busy || (advanceTake ? !_vm.IsHolding : !_vm.IsReady)) return;
        _busy = true; // set first so the layout doesn't flicker back while advancing
        if (advanceTake)
        {
            _vm.NextTake();
            await TopStick.RotateToAsync(_openAngle, OpenMs, Easing.CubicOut);
        }
        LayoutForSize(); // "expand after clap" widens the clapper now
        foreach (var field in new VisualElement[] { ShowEntry, SceneEntry, ShotEntry, TakeEntry, NotesEntry, FpsPicker })
            field.Unfocus();

        _countdownCts = new CancellationTokenSource();
        try
        {
            await RunCountdownAsync(_vm.Settings.CountdownSeconds, _countdownCts.Token);
            await ClapAsync();
        }
        catch (OperationCanceledException)
        {
            _vm.State = SlateState.Ready;
            _ = TopStick.RotateToAsync(_openAngle, OpenMs, Easing.CubicOut);
        }
        finally
        {
            _countdownCts.Dispose();
            _countdownCts = null;
            _busy = false;
            LayoutForSize();
        }
    }

    async Task RunCountdownAsync(int seconds, CancellationToken ct)
    {
        if (seconds <= 0) return;
        _vm.State = SlateState.Counting;
        var sw = Stopwatch.StartNew();
        for (int i = seconds; i >= 1; i--)
        {
            _vm.CountdownValue = i;
            if (_vm.Settings.SoundEnabled && _vm.Settings.CountdownBeeps) _sound.PlayTick(final: i == 1);
            Pulse();
            // Schedule against the stopwatch so the count never drifts.
            var due = TimeSpan.FromSeconds(seconds - i + 1) - sw.Elapsed;
            if (due > TimeSpan.Zero) await Task.Delay(due, ct);
            ct.ThrowIfCancellationRequested();
        }
    }

    void Pulse()
    {
        TopStick.CancelAnimations();
        _ = TopStick.RotateToAsync(_openAngle - 3, 90, Easing.CubicOut)
            .ContinueWith(_ => Dispatcher.Dispatch(() => _ = TopStick.RotateToAsync(_openAngle, 160, Easing.CubicIn)));
    }

    async Task ClapAsync()
    {
        _vm.State = SlateState.Counting; // keep fields locked during the slam
        TopStick.CancelAnimations();

        bool sound = _vm.Settings.SoundEnabled;
        int lead = _vm.Settings.AudioLeadMs;

        // The visual close and the audio must coincide. "Audio lead" starts the sound early
        // on devices whose audio output lags behind the screen.
        Task close;
        if (lead >= CloseMs)
        {
            if (sound) _sound.PlayClap();
            await Task.Delay(lead - (int)CloseMs);
            close = TopStick.RotateToAsync(0, CloseMs, Easing.CubicIn);
        }
        else
        {
            close = TopStick.RotateToAsync(0, CloseMs, Easing.CubicIn);
            await Task.Delay((int)CloseMs - lead);
            if (sound) _sound.PlayClap();
        }
        await close;
        TopStick.Rotation = 0;

        var clappedAt = DateTime.Now;
        _ = FlashAsync();
        TryHaptic();
        _vm.RecordClap(clappedAt);
    }

    async Task FlashAsync()
    {
        Flash.CancelAnimations();
        Flash.Color = _vm.Settings.FlashColor;
        Flash.Opacity = 1;
        await Task.Delay(70);
        await Flash.FadeToAsync(0, 380, Easing.CubicOut);
    }

    static void TryHaptic()
    {
        try { HapticFeedback.Default.Perform(HapticFeedbackType.LongPress); } catch { /* not supported */ }
    }

    void OnCancelCountdown(object? sender, EventArgs e) => _countdownCts?.Cancel();

    // ---------------- After the clap ----------------

    void OnHoldTapped(object? sender, TappedEventArgs e)
    {
        if (!_vm.IsHolding) return;

        if (IsInside(SceneCell, e)) _vm.NextScene();
        else if (IsInside(ShotCell, e)) _vm.NextShot();
        else _vm.NextTake();

        _ = TopStick.RotateToAsync(_openAngle, OpenMs, Easing.CubicOut);
    }

    static bool IsInside(VisualElement cell, TappedEventArgs e)
    {
        var p = e.GetPosition(cell);
        return p is { } pt && pt.X >= 0 && pt.Y >= 0 && pt.X <= cell.Width && pt.Y <= cell.Height;
    }
}
