using ClapSlate.Services;

namespace ClapSlate;

public partial class App : Application
{
    readonly SettingsService _settings;
    readonly RemoteTriggerService _remote;

    public App(SettingsService settings, RemoteTriggerService remote)
    {
        InitializeComponent();
        _settings = settings;
        _remote = remote;
        UserAppTheme = AppTheme.Dark; // a slate is always dark: easier on set, readable on camera
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell())
        {
            Title = "ClapSlate",
            MinimumWidth = 480,
            MinimumHeight = 360,
            Width = 1180,   // landscape by default on desktop
            Height = 720,
        };

        // Remote triggers only while the app is in front; re-apply keep-screen-on after returning.
        window.Resumed += (_, _) => { _remote.SetAppActive(true); _settings.ApplyKeepScreenOn(); _settings.ApplyOrientation(); };
        window.Stopped += (_, _) => _remote.SetAppActive(false);
        window.Created += (_, _) => { _settings.ApplyKeepScreenOn(); _settings.ApplyOrientation(); };
        return window;
    }
}
