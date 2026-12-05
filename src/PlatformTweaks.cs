using Microsoft.Maui.Handlers;

namespace ClapSlate;

/// <summary>Strips native underlines/borders from text fields so they look chalked onto the slate.</summary>
static class PlatformTweaks
{
    public static void Apply()
    {
        EntryHandler.Mapper.AppendToMapping("SlateBorderless", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = null;
#elif MACCATALYST || IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#endif
        });
        PickerHandler.Mapper.AppendToMapping("SlateBorderless", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#endif
        });
    }
}
