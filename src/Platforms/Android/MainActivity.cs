using Android.App;
using Android.Content.PM;
using Android.OS;

namespace ClapSlate;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    WindowSoftInputMode = Android.Views.SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    /// <summary>Volume and media keys trigger the clap when enabled in Settings and the slate is showing.</summary>
    public override bool DispatchKeyEvent(Android.Views.KeyEvent? e)
    {
        if (e is not null && ClapSlate.Services.RemoteTriggerService.Instance?.HandleKeyEvent(e) == true)
            return true;
        return base.DispatchKeyEvent(e);
    }
}
