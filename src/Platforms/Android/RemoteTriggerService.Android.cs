using Android.Content;
using Android.Media.Session;
using Android.Views;

namespace ClapSlate.Services;

public sealed partial class RemoteTriggerService
{
    MediaSession? _session;

    /// <summary>Maps Android key codes to trigger kinds (null = not ours).</summary>
    public static RemoteKind? KindOf(Keycode code) => code switch
    {
        Keycode.VolumeUp or Keycode.VolumeDown => RemoteKind.Volume,
        Keycode.MediaPlayPause or Keycode.MediaPlay or Keycode.MediaPause or Keycode.Headsethook => RemoteKind.Media,
        _ => null,
    };

    /// <summary>
    /// Called from MainActivity.DispatchKeyEvent: volume keys, Bluetooth HID remotes/keyboards and
    /// wired headset buttons arrive here while the app is in front.
    /// </summary>
    public bool HandleKeyEvent(KeyEvent e)
    {
        if (KindOf(e.KeyCode) is not { } kind || !WantsKey(kind)) return false;
        if (e.Action == KeyEventActions.Down && e.RepeatCount == 0) TryHandle(kind);
        return true; // swallow both down and up so the volume doesn't change
    }

    // Bluetooth headphones (AVRCP) deliver play/pause to the active media session rather than
    // to the foreground window, so while listening we hold a session that claims those buttons.
    partial void StartMediaSession()
    {
        _session ??= new MediaSession(Platform.AppContext, "ClapSlate");
        _session.SetCallback(new SessionCallback(this));
        var state = new PlaybackState.Builder()
            .SetActions(PlaybackState.ActionPlay | PlaybackState.ActionPause | PlaybackState.ActionPlayPause)!
            .SetState(PlaybackStateCode.Playing, 0, 1f)!
            .Build();
        _session.SetPlaybackState(state);
        _session.Active = true;
    }

    partial void StopMediaSession()
    {
        if (_session is null) return;
        _session.Active = false;
        _session.Release();
        _session.Dispose();
        _session = null;
    }

    sealed class SessionCallback(RemoteTriggerService owner) : MediaSession.Callback
    {
        public override bool OnMediaButtonEvent(Intent mediaButtonIntent)
        {
            KeyEvent? ev = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? mediaButtonIntent.GetParcelableExtra(Intent.ExtraKeyEvent, Java.Lang.Class.FromType(typeof(KeyEvent))) as KeyEvent
#pragma warning disable CA1422 // pre-33 API, used only below 33
                : mediaButtonIntent.GetParcelableExtra(Intent.ExtraKeyEvent) as KeyEvent;
#pragma warning restore CA1422
            if (ev is not null && KindOf(ev.KeyCode) == RemoteKind.Media)
            {
                if (ev.Action == KeyEventActions.Down && ev.RepeatCount == 0) owner.TryHandle(RemoteKind.Media);
                return true;
            }
            return base.OnMediaButtonEvent(mediaButtonIntent);
        }

        // Transport commands from controllers that skip key events (watches, car head units).
        public override void OnPlay() => owner.TryHandle(RemoteKind.Media);
        public override void OnPause() => owner.TryHandle(RemoteKind.Media);
    }
}
