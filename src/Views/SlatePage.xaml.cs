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
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SlateViewModel.State)) { LayoutForSize(); UpdateNotesOverflow(); }
            else if (e.PropertyName == nameof(SlateViewModel.Notes)) FitNotes(); // e.g. cleared after a take
        };
        _remote.Triggered += OnRemoteTriggered;
        ApplyStripeStyle();
        SizeChanged += (_, _) => Safely(LayoutForSize);
        Board.SizeChanged += (_, _) => Safely(() => ApplyBoardSplit()); // re-clamps the saved row heights for the new size, then sizes the text
    }

    /// <summary>
    /// Layout callbacks run from the native layout pass, where an unhandled exception kills the app (it surfaces as a
    /// JavaProxyThrowable). The next size change lays everything out again, so log and carry on.
    /// </summary>
    static void Safely(Action layout)
    {
        try { layout(); }
        catch (Exception ex) { Debug.WriteLine($"Layout pass failed: {ex}"); }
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
            case nameof(SettingsService.TimecodeModeIndex):
            case nameof(SettingsService.GtcShowHours):
            case SettingsService.GtcStateChanged:
                _vm.RefreshTimeDisplay();
                SizeBoardText(); // the timecode's length can change (GTC without hours is shorter)
                break;
            case nameof(SettingsService.ClapperLayoutIndex): LayoutForSize(); break;
            case SettingsService.BoardSplitChanged: ApplyBoardSplit(); break; // Settings → Reset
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

        // Landscape phones: no tab bar and no status/navigation bars, so the board gets the whole short screen.
        // Full-screen mode hides them everywhere.
        bool compact = landscape && DeviceInfo.Current.Idiom == DeviceIdiom.Phone;
        if (_isLandscape != landscape)
        {
            _isLandscape = landscape;
            _compact = compact;
            ArrangeControls(landscape);
            ApplyBoardSplit(); // each orientation has its own saved row split
        }
        Shell.SetTabBarIsVisible(this, !(compact || full));
        NavButtons.IsVisible = compact && !full;
        CornerNav.IsVisible = full;
        ControlsPanel.IsVisible = !hidden;
        SetImmersive((full || compact) && IsVisibleOnScreen);

        int span = landscape && !hidden ? 1 : 2;
        Grid.SetColumnSpan(StickArea, span);
        Grid.SetColumnSpan(Board, span);
        Grid.SetColumnSpan(CountdownOverlay, span);
        Grid.SetColumnSpan(SplitHandle, span);
        Grid.SetColumnSpan(NotesHandle, span);
        // The handles sit above the countdown overlay, so hide them while it's up (a tap there cancels).
        SplitHandle.IsVisible = NotesHandle.IsVisible = !_vm.IsCounting;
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

    // ---------------- Board rows (drag the lines above DATE/TIME/FPS and above NOTES) ----------------

    // SHOW is a fixed sixth of the board. The rest ("flex") is NOTES (share _notes) and, above it, the numbers and
    // DATE/TIME/FPS rows, which divide what's left by _split.
    const double ShowShare = 1.0 / 6;
    const double DefaultNotes = 0.2;    // one line of notes, as before NOTES could be resized
    const double NotesMinHeight = 30;   // caption + one 12 pt line
    const double NumbersMinHeight = 64; // caption + digits
    const double InfoMinHeight = 52;    // caption + one line
    bool _compact;                      // landscape phone: short board, its own split, single time line
    double _split = 2.0 / 3;            // share of the numbers + DATE/TIME/FPS height given to the numbers row
    double _notes = DefaultNotes;       // share of the flex height given to NOTES
    double _panStartSplit, _panStartNotesH, _panNumbersH;

    /// <summary>The split saved for the current orientation, or the default: even on landscape phones, 2 : 1 elsewhere.</summary>
    double SavedSplit
    {
        get => _vm.Settings.GetBoardSplit(_isLandscape == true) ?? (_compact ? 0.5 : 2.0 / 3);
        set => _vm.Settings.SetBoardSplit(_isLandscape == true, value);
    }

    double SavedNotes
    {
        get => _vm.Settings.GetBoardNotes(_isLandscape == true) ?? DefaultNotes;
        set => _vm.Settings.SetBoardNotes(_isLandscape == true, value);
    }

    double BoardInnerHeight => Board.Height - 2 * Board.StrokeThickness - Board.Padding.VerticalThickness;
    double FlexHeight(double inner) => inner - Math.Round(inner * ShowShare);

    /// <summary>Row heights (SHOW, numbers, DATE/TIME/FPS, NOTES) for a board of inner height <paramref name="inner"/>.</summary>
    (double show, double numbers, double info, double notes) RowHeights(double inner)
    {
        // Never negative: mid-rotation the board can be briefly tiny, and a negative GridLength throws.
        inner = Math.Max(0, inner);
        double show = Math.Round(inner * ShowShare), flex = inner - show;
        double notes = Math.Min(flex, Math.Round(flex * _notes)), middle = flex - notes;
        double numbers = Math.Round(middle * _split);
        return (show, numbers, Math.Max(0, middle - numbers), notes);
    }

    /// <summary>A GridLength that can't throw on a negative or non-finite size (which a transient layout pass can produce).</summary>
    static GridLength Px(double v) => new(double.IsFinite(v) ? Math.Max(0, v) : 0);

    void ApplyBoardSplit(double? split = null, double? notes = null)
    {
        double inner = BoardInnerHeight;
        _notes = ClampNotes(notes ?? SavedNotes, inner);
        _split = ClampSplit(split ?? SavedSplit, FlexHeight(inner) * (1 - _notes));
        // Exact sizes, not star ratios: MAUI's star sizing sometimes left the grid short of the board (a gap under
        // NOTES; at the clap in landscape, a band down the right side). Absolute rows and columns always add up to
        // the board's inner size.
        double innerW = Board.Width - 2 * Board.StrokeThickness - Board.Padding.HorizontalThickness;
        if (innerW > 0)
        {
            double col = Math.Round(innerW / 3);
            BoardGrid.ColumnDefinitions[0].Width = Px(col);
            BoardGrid.ColumnDefinitions[1].Width = Px(col);
            BoardGrid.ColumnDefinitions[2].Width = Px(innerW - 2 * col);
        }
        if (inner > 0)
        {
            var (show, numbers, info, notesH) = RowHeights(inner);
            BoardGrid.RowDefinitions[0].Height = Px(show);
            BoardGrid.RowDefinitions[1].Height = Px(numbers);
            BoardGrid.RowDefinitions[2].Height = Px(info);
            BoardGrid.RowDefinitions[3].Height = Px(notesH);
            PlaceHandles(show, numbers, info);
        }
        SizeBoardText();
    }

    /// <summary>Put the drag handles on the row lines. They live outside the board (above the after-clap tap catcher).</summary>
    void PlaceHandles(double show, double numbers, double info)
    {
        double top = Board.StrokeThickness + Board.Padding.Top;
        double splitLine = top + show + numbers, notesLine = splitLine + info;
        SplitHandle.Margin = new Thickness(0, splitLine - 26, 0, 0);
        NotesHandle.Margin = new Thickness(0, notesLine - NotesHandle.HeightRequest / 2, 0, 0);
    }

    /// <summary>Keep both rows tall enough for their caption and a readable line of text.</summary>
    static double ClampSplit(double split, double middle)
    {
        if (middle <= 0) return Math.Clamp(split, 0.25, 0.8);
        double min = Math.Clamp(NumbersMinHeight / middle, 0.2, 0.5);
        double max = Math.Clamp(1 - InfoMinHeight / middle, 0.5, 0.85);
        return Math.Clamp(split, min, max);
    }

    /// <summary>NOTES: at least one line; at most what leaves the numbers and DATE/TIME/FPS rows their minimums.</summary>
    double ClampNotes(double share, double inner)
    {
        double flex = FlexHeight(inner);
        if (flex <= 0) return Math.Clamp(share, 0.1, 0.6);
        double min = NotesMinHeight / flex;
        double max = Math.Min(0.7, (flex - NumbersMinHeight - InfoMinHeight) / flex);
        return Math.Clamp(share, min, Math.Max(min, max));
    }

    void BeginRowDrag(BoxView grip)
    {
        UnlockAfterClap(); // a drag on the clap screen also moves on to the next take
        grip.Opacity = 1;
        foreach (var field in new VisualElement[] { ShowEntry, SceneEntry, ShotEntry, TakeEntry, NotesEntry })
            field.Unfocus();
    }

    void OnSplitPan(object? sender, PanUpdatedEventArgs e)
    {
        double middle = FlexHeight(BoardInnerHeight) * (1 - _notes);
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _panStartSplit = _split;
                BeginRowDrag(SplitGrip);
                break;
            case GestureStatus.Running when middle > 0:
                ApplyBoardSplit(_panStartSplit + e.TotalY / middle, _notes);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                SplitGrip.Opacity = 0;
                SavedSplit = _split;
                break;
        }
    }

    /// <summary>Drag the line above NOTES: NOTES grows or shrinks against DATE/TIME/FPS; the numbers row keeps its height.</summary>
    void OnNotesPan(object? sender, PanUpdatedEventArgs e)
    {
        double flex = FlexHeight(BoardInnerHeight);
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _panStartNotesH = flex * _notes;
                _panNumbersH = flex * (1 - _notes) * _split;
                BeginRowDrag(NotesGrip);
                break;
            case GestureStatus.Running when flex > 0:
                double notes = ClampNotes((_panStartNotesH - e.TotalY) / flex, BoardInnerHeight);
                double middle = flex * (1 - notes);
                ApplyBoardSplit(_panNumbersH / middle, notes);
                break;
            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                NotesGrip.Opacity = 0;
                SavedNotes = _notes;
                SavedSplit = _split;
                break;
        }
    }

    /// <summary>A tap on a drag handle: after the clap it counts as a tap on the slate; while editing, the notes handle focuses NOTES.</summary>
    void OnHandleTapped(object? sender, TappedEventArgs e)
    {
        if (_vm.IsHolding) OnHoldTapped(sender, e);
        else if (_vm.IsReady && sender == NotesHandle) NotesEntry.Focus();
    }

    bool _immersive;

    /// <summary>Android: hide the status and navigation bars in full-screen mode and on landscape phones (swipe from an edge to peek).</summary>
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

        double cellW = bw / 3;
        var (thinRowH, numbersRowH, infoRowH, _) = RowHeights(bh); // matches BoardGrid's rows (ApplyBoardSplit)

        double caption = Math.Clamp(Math.Min(infoRowH * 0.16, cellW * 0.06), 9, 18);
        double number = Math.Clamp(Math.Min(cellW * 0.36, (numbersRowH - caption * 1.6) * 0.72), 22, 180);

        // Monospace time must fit its cell: ~0.62 em per character. The large line is whichever of time of day /
        // timecode is primary; its length varies (12-hour clock, GTC with or without hours).
        // DATE (10 characters) shares this size, so never size for fewer characters than the date.
        int timeChars = Math.Max(_vm.DateText.Length, _vm.PrimaryTimeText.Length);
        // Height budget for the TIME box: caption + large line, plus the other one (0.6 × large, gray) below it
        // whenever the box is tall enough for both with the large line at 75%+ of the size it would have alone.
        // Otherwise (e.g. a landscape phone at the default split) only the large one shows; tap TIME to switch.
        double avail = infoRowH - caption * 1.5 - 12;
        double widthFont = (cellW - 20) * 0.92 / (0.62 * timeChars);
        bool showSub = avail / 2.05 >= Math.Min(Math.Min(widthFont, 52), avail / 1.3) * 0.75;
        SubTimeLabel.IsVisible = DateSubSpacer.IsVisible = FpsSubSpacer.IsVisible = showSub;
        double info = Math.Clamp(Math.Min(widthFont, showSub ? avail / 2.05 : avail / 1.3), 11, 52);
        double thin = Math.Clamp(thinRowH * 0.42, 12, 36);

        Resources["CaptionFontSize"] = caption;
        Resources["GtcIconSize"] = caption * 1.1;
        Resources["NumberFontSize"] = number;
        Resources["InfoFontSize"] = info;
        Resources["SubInfoFontSize"] = Math.Max(9, info * 0.6);
        Resources["ShowFontSize"] = thin;
        // From the SHOW row, not the NOTES row: a taller NOTES row holds more lines rather than bigger text.
        _notesMaxFont = Math.Max(NotesMinFont, thin * 0.9);
        FitNotes();
        Resources["CountdownFontSize"] = Math.Clamp(Math.Min(bh * 0.6, bw * 0.35), 60, 420);
    }

    // ---------------- Notes: wrap, shrink to fit, flag overflow ----------------

    const double NotesMinFont = 12;   // smallest notes text; below this the field turns yellow instead
    const double EditorSidePadding = 10; // the editor's own left + right inset, which the measuring label lacks
    double _notesMaxFont = 16;
    bool _notesOverflow;

    void OnNotesTextChanged(object? sender, TextChangedEventArgs e) => FitNotes();
    void OnNotesAreaSizeChanged(object? sender, EventArgs e) => FitNotes();

    /// <summary>
    /// Largest notes font, from the row's size down to <see cref="NotesMinFont"/>, at which the wrapped text fits
    /// the row. If it doesn't fit even at the minimum, the field is highlighted yellow: typing still works and the
    /// full text is logged, but the slate shows only what fits.
    /// </summary>
    bool _fittingNotes;

    void FitNotes()
    {
        double w = NotesMeasure.Width - EditorSidePadding, h = NotesMeasure.Height;
        if (w <= 0 || h <= 0 || _fittingNotes) return;
        _fittingNotes = true;
        try { FitNotesCore(w, h); }
        finally { _fittingNotes = false; }
    }

    void FitNotesCore(double w, double h)
    {
        string text = _vm.Notes;

        double font = _notesMaxFont;
        bool overflow = false;
        if (!string.IsNullOrEmpty(text) && !Fits(_notesMaxFont))
        {
            if (!Fits(NotesMinFont)) { font = NotesMinFont; overflow = true; }
            else
            {
                double lo = NotesMinFont, hi = _notesMaxFont; // lo fits, hi doesn't
                while (hi - lo > 0.5)
                {
                    double mid = (lo + hi) / 2;
                    if (Fits(mid)) lo = mid; else hi = mid;
                }
                font = lo;
            }
        }

        Resources["NotesFontSize"] = font;
        NotesLabel.MaxLines = Math.Max(1, (int)(h / (font * 1.2)));
        _notesOverflow = overflow;
        UpdateNotesOverflow();
        // Overflowing text starts at the top so the field scrolls from the first line, not the middle.
        NotesEntry.VerticalTextAlignment = overflow ? TextAlignment.Start : TextAlignment.Center;

        bool Fits(double size)
        {
            NotesMeasure.FontSize = size;
            NotesMeasure.Text = text;
            return NotesMeasure.Measure(w, double.PositiveInfinity).Height <= h;
        }
    }

    /// <summary>The yellow overflow warning is for whoever is typing; it never shows on camera after the clap.</summary>
    void UpdateNotesOverflow() => NotesOverflow.IsVisible = _notesOverflow && _vm.IsReady;

    void OnGtcPlayPause(object? sender, TappedEventArgs e) { _vm.ToggleGtc(); SizeBoardText(); }
    void OnGtcReset(object? sender, TappedEventArgs e) { _vm.ResetGtc(); SizeBoardText(); }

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
        if (!_vm.IsHolding || _busy) return;

        if (IsInside(SceneCell, e)) _vm.NextScene();
        else if (IsInside(ShotCell, e)) _vm.NextShot();
        else _vm.NextTake();

        _ = TopStick.RotateToAsync(_openAngle, OpenMs, Easing.CubicOut);
    }

    /// <summary>A drag anywhere on the clap screen: next take, as a tap would, so the slate is editable again.</summary>
    void OnHoldPan(object? sender, PanUpdatedEventArgs e)
    {
        if (e.StatusType == GestureStatus.Started) UnlockAfterClap();
    }

    void UnlockAfterClap()
    {
        if (!_vm.IsHolding || _busy) return;
        _vm.NextTake();
        _ = TopStick.RotateToAsync(_openAngle, OpenMs, Easing.CubicOut);
    }

    static bool IsInside(VisualElement cell, TappedEventArgs e)
    {
        var p = e.GetPosition(cell);
        return p is { } pt && pt.X >= 0 && pt.Y >= 0 && pt.X <= cell.Width && pt.Y <= cell.Height;
    }
}
