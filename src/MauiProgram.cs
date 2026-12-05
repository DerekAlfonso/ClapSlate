using ClapSlate.Services;
using ClapSlate.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Plugin.Maui.Audio;

namespace ClapSlate;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .AddAudio()
            .ConfigureLifecycleEvents(events =>
            {
#if WINDOWS
                events.AddWindows(w => w.OnWindowCreated(RemoteTriggerService.HookWindow));
#endif
            });

        builder.Services.AddSingleton(Preferences.Default);
        builder.Services.AddSingleton(FileSaver.Default);
        builder.Services.AddSingleton<SettingsService>();
        builder.Services.AddSingleton<TakeLogService>();
        builder.Services.AddSingleton<SoundService>();
        builder.Services.AddSingleton<ExportService>();
        builder.Services.AddSingleton<RemoteTriggerService>();
        builder.Services.AddSingleton<SlateViewModel>();

        builder.Services.AddSingleton<SlatePage>();
        builder.Services.AddSingleton<LogPage>();
        builder.Services.AddSingleton<SettingsPage>();

        PlatformTweaks.Apply();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
