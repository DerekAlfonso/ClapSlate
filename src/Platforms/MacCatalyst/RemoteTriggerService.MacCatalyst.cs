using Foundation;
using MediaPlayer;

namespace ClapSlate.Services;

public sealed partial class RemoteTriggerService
{
    NSObject? _toggleTarget, _playTarget, _pauseTarget;

    // Bluetooth headphones, AirPods and the keyboard's play/pause key reach the "Now Playing" app
    // through MPRemoteCommandCenter.
    partial void StartMediaSession()
    {
        var cc = MPRemoteCommandCenter.Shared;
        cc.TogglePlayPauseCommand.Enabled = true;
        cc.PlayCommand.Enabled = true;
        cc.PauseCommand.Enabled = true;
        _toggleTarget = cc.TogglePlayPauseCommand.AddTarget(OnRemoteCommand);
        _playTarget = cc.PlayCommand.AddTarget(OnRemoteCommand);
        _pauseTarget = cc.PauseCommand.AddTarget(OnRemoteCommand);
        MPNowPlayingInfoCenter.DefaultCenter.NowPlaying = new MPNowPlayingInfo { Title = "ClapSlate remote clap", PlaybackRate = 1 };
    }

    partial void StopMediaSession()
    {
        var cc = MPRemoteCommandCenter.Shared;
        if (_toggleTarget is not null) cc.TogglePlayPauseCommand.RemoveTarget(_toggleTarget);
        if (_playTarget is not null) cc.PlayCommand.RemoveTarget(_playTarget);
        if (_pauseTarget is not null) cc.PauseCommand.RemoveTarget(_pauseTarget);
        _toggleTarget = _playTarget = _pauseTarget = null;
        MPNowPlayingInfoCenter.DefaultCenter.NowPlaying = new MPNowPlayingInfo();
    }

    MPRemoteCommandHandlerStatus OnRemoteCommand(MPRemoteCommandEvent e)
    {
        TryHandle(RemoteKind.Media);
        return MPRemoteCommandHandlerStatus.Success;
    }
}
