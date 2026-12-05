using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Media;

namespace ClapSlate.Services;

public sealed partial class RemoteTriggerService
{
    Windows.Media.Playback.MediaPlayer? _player;

    const int VK_VOLUME_DOWN = 0xAE, VK_VOLUME_UP = 0xAF, VK_MEDIA_PLAY_PAUSE = 0xB3, VK_PLAY = 0xFA;

    /// <summary>Hook keyboard-style triggers (media keys, Bluetooth remotes that act as keyboards).</summary>
    public static void HookWindow(Microsoft.UI.Xaml.Window window)
    {
        bool hooked = false;
        window.Activated += (_, _) =>
        {
            if (hooked || window.Content is not UIElement root) return;
            hooked = true;
            root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnKeyDown), handledEventsToo: true);
        };
    }

    static void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        RemoteKind? kind = (int)e.Key switch
        {
            VK_VOLUME_DOWN or VK_VOLUME_UP => RemoteKind.Volume,
            VK_MEDIA_PLAY_PAUSE or VK_PLAY => RemoteKind.Media,
            _ => null,
        };
        if (kind is { } k && Instance?.TryHandle(k) == true) e.Handled = true;
    }

    // Bluetooth headphones and media keys are routed through the System Media Transport Controls.
    partial void StartMediaSession()
    {
        _player ??= new Windows.Media.Playback.MediaPlayer();
        _player.CommandManager.IsEnabled = false;
        var smtc = _player.SystemMediaTransportControls;
        smtc.IsEnabled = true;
        smtc.IsPlayEnabled = true;
        smtc.IsPauseEnabled = true;
        smtc.PlaybackStatus = MediaPlaybackStatus.Playing;
        smtc.DisplayUpdater.Type = MediaPlaybackType.Music;
        smtc.DisplayUpdater.MusicProperties.Title = "ClapSlate remote clap";
        smtc.DisplayUpdater.Update();
        smtc.ButtonPressed -= OnSmtcButton;
        smtc.ButtonPressed += OnSmtcButton;
    }

    partial void StopMediaSession()
    {
        if (_player is null) return;
        var smtc = _player.SystemMediaTransportControls;
        smtc.ButtonPressed -= OnSmtcButton;
        smtc.IsEnabled = false;
        _player.Dispose();
        _player = null;
    }

    void OnSmtcButton(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs e)
    {
        if (e.Button is SystemMediaTransportControlsButton.Play or SystemMediaTransportControlsButton.Pause)
            TryHandle(RemoteKind.Media);
    }
}
