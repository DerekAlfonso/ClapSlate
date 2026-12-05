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
            // No vertical padding (Material adds ~12dp above and below), so a field is as tall as its text and the
            // slate's auto-sized fonts fit short rows instead of being clipped.
            var pv = handler.PlatformView;
            pv.SetPadding(pv.PaddingLeft, 0, pv.PaddingRight, 0);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            handler.PlatformView.Background = null;
#elif MACCATALYST || IOS
            handler.PlatformView.BorderStyle = UIKit.UITextBorderStyle.None;
#endif
        });
        EditorHandler.Mapper.AppendToMapping("SlateBorderless", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            var pv = handler.PlatformView;
            pv.SetPadding(pv.PaddingLeft, 0, pv.PaddingRight, 0);
#elif WINDOWS
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
#endif
        });
        PickerHandler.Mapper.AppendToMapping("SlateBorderless", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList =
                Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
            // No vertical padding, as for Entry: otherwise the FPS value sits off-center and is clipped in short rows.
            var pv = handler.PlatformView;
            pv.SetPadding(pv.PaddingLeft, 0, pv.PaddingRight, 0);
#endif
        });
    }
}
