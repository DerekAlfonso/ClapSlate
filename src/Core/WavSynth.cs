namespace ClapSlate.Core;

/// <summary>
/// Synthesizes the slate's sounds as 16-bit mono PCM WAV files in memory, so the app
/// ships no audio assets and the clap transient is sharp and deterministic.
/// </summary>
public static class WavSynth
{
    public const int SampleRate = 44100;

    /// <summary>A sharp wooden "clack": noise transient + two damped resonances.</summary>
    public static byte[] Clap()
    {
        int n = (int)(SampleRate * 0.40);
        var s = new float[n];
        var rng = new Random(1234);
        float prevNoise = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SampleRate;
            float white = (float)(rng.NextDouble() * 2 - 1);
            float bright = white - prevNoise;          // crude high-pass: crisp crack
            prevNoise = white;

            double crack = bright * Math.Exp(-t / 0.010) * 1.0;
            double body = white * Math.Exp(-t / 0.045) * 0.35;
            double knock = Math.Sin(2 * Math.PI * 185 * t) * Math.Exp(-t / 0.050) * 0.55
                         + Math.Sin(2 * Math.PI * 440 * t) * Math.Exp(-t / 0.025) * 0.30
                         + Math.Sin(2 * Math.PI * 1150 * t) * Math.Exp(-t / 0.012) * 0.20;
            double attack = Math.Min(1.0, t / 0.0006); // ~0.6 ms rise: avoids a click artefact
            s[i] = (float)((crack + body + knock) * attack);
        }
        return ToWav(Normalize(s, 0.97f));
    }

    /// <summary>Sine beep with short fades (countdown tick).</summary>
    public static byte[] Beep(double frequency, int durationMs, float amplitude = 0.6f)
    {
        int n = SampleRate * durationMs / 1000;
        int fade = SampleRate * 5 / 1000;
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            double env = Math.Min(1.0, Math.Min((double)i / fade, (double)(n - 1 - i) / fade));
            s[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / SampleRate) * env * amplitude);
        }
        return ToWav(s);
    }

    static float[] Normalize(float[] s, float peak)
    {
        float max = 0;
        foreach (var v in s) max = Math.Max(max, Math.Abs(v));
        if (max > 0) for (int i = 0; i < s.Length; i++) s[i] = s[i] / max * peak;
        return s;
    }

    public static byte[] ToWav(float[] samples)
    {
        int dataBytes = samples.Length * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + dataBytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(dataBytes);
        foreach (var v in samples)
            w.Write((short)Math.Clamp(Math.Round(v * short.MaxValue), short.MinValue, short.MaxValue));
        w.Flush();
        return ms.ToArray();
    }
}
