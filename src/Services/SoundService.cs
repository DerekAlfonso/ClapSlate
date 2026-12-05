using ClapSlate.Core;
using Plugin.Maui.Audio;

namespace ClapSlate.Services;

/// <summary>Pre-loaded players for the clap and countdown beeps (pre-loading keeps latency low).</summary>
public sealed class SoundService : IDisposable
{
    readonly IAudioManager _audio;
    IAudioPlayer? _clap, _tick, _finalTick, _silence;

    public SoundService(IAudioManager audio) => _audio = audio;

    void EnsureLoaded()
    {
        if (_clap is not null) return;
        _clap = Create(WavSynth.Clap());
        _tick = Create(WavSynth.Beep(1000, 110));
        _finalTick = Create(WavSynth.Beep(2000, 220));
        _silence = Create(WavSynth.ToWav(new float[WavSynth.SampleRate / 10]));
    }

    IAudioPlayer? Create(byte[] wav)
    {
        try { return _audio.CreatePlayer(new MemoryStream(wav)); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Audio init failed: {ex}"); return null; }
    }

    public void Preload() { try { EnsureLoaded(); } catch { } }

    public void PlayClap() => Play(ref _clap);
    /// <summary>
    /// Plays 100 ms of silence. The OS routes Bluetooth play/pause to the app that most recently
    /// played audio, so this claims the buttons as soon as the slate opens.
    /// </summary>
    public void PlaySilence() => Play(ref _silence);

    public void PlayTick(bool final) { if (final) Play(ref _finalTick); else Play(ref _tick); }

    void Play(ref IAudioPlayer? player)
    {
        try
        {
            EnsureLoaded();
            if (player is null) return;
            if (player.IsPlaying) player.Stop();
            player.Seek(0);
            player.Play();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Audio play failed: {ex}");
        }
    }

    public void Dispose()
    {
        _clap?.Dispose(); _tick?.Dispose(); _finalTick?.Dispose(); _silence?.Dispose();
    }
}
