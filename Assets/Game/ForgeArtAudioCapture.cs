using System;
using System.IO;
using UnityEngine;

// Optional, bounded recording of the game's listener mix for verification clips.
internal sealed class ForgeArtAudioCapture : MonoBehaviour
{
    private readonly object gate = new();
    private short[] samples;
    private int rate, channels, length;
    private long firstBlockTime;
    private string path;

    internal static void TryAttach(GameObject listener)
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-art-record-audio");
        if (index < 0 || index + 1 >= args.Length) return;
        var capture = listener.AddComponent<ForgeArtAudioCapture>();
        capture.path = args[index + 1];
        capture.rate = AudioSettings.outputSampleRate;
        capture.samples = new short[capture.rate * 2 * 60];
    }

    void OnAudioFilterRead(float[] data, int channelCount)
    {
        lock (gate)
        {
            if (samples == null || length == samples.Length || channelCount < 1 || channelCount > 2) return;
            if (length == 0)
            {
                firstBlockTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                channels = channelCount;
            }
            if (channels != channelCount) return;
            int count = Math.Min(data.Length, samples.Length - length);
            for (int i = 0; i < count; i++)
                samples[length + i] = (short)(Math.Max(-1f, Math.Min(1f, data[i])) * short.MaxValue);
            length += count;
        }
    }

    void OnDestroy()
    {
        lock (gate)
        {
            if (length == 0 || string.IsNullOrEmpty(path))
            {
                if (path != null) Debug.LogWarning("ART AUDIO: no game audio samples captured");
                return;
            }

            try
            {
                using var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew));
                writer.Write(new byte[] {82,73,70,70});      // RIFF
                writer.Write(36 + length * sizeof(short));
                writer.Write(new byte[] {87,65,86,69,102,109,116,32}); // WAVEfmt
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(rate);
                writer.Write(rate * channels * sizeof(short));
                writer.Write((short)(channels * sizeof(short)));
                writer.Write((short)16);
                writer.Write(new byte[] {100,97,116,97});    // data
                writer.Write(length * sizeof(short));
                for (int i = 0; i < length; i++) writer.Write(samples[i]);
                Debug.Log($"ART AUDIO firstUtcMs={firstBlockTime} rate={rate} channels={channels} samples={length}");
            }
            catch (IOException error)
            {
                Debug.LogWarning("ART AUDIO could not save: " + error.Message);
            }
            samples = null;
        }
    }
}

