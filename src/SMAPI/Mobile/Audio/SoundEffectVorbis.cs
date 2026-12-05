using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace StardewModdingAPI.Mobile.Facade;

public class SoundEffectVorbis : SoundEffect
{
    public SoundEffectVorbis(byte[] buffer, int sampleRate, AudioChannels channels) : base(buffer, sampleRate, channels)
    {
    }

    public SoundEffectVorbis(byte[] buffer, int offset, int count, int sampleRate, AudioChannels channels, int loopStart, int loopLength) : base(buffer, offset, count, sampleRate, channels, loopStart, loopLength)
    {
    }

    static readonly FieldInfo _duration_FI = AccessTools.Field(typeof(SoundEffect), "_duration");
    static readonly MethodInfo Initialize_MI = AccessTools.Method(typeof(SoundEffect), "Initialize");
    static readonly MethodInfo PlatformInitializePcm_MI = AccessTools.Method(typeof(SoundEffect), "PlatformInitializePcm");

    const int DecodeChunkValues = 8192;
    const int BytesPerSample = 2;
    const int FileBufferSize = 64 * 1024;

    /// <summary>Fully decoded PCM data. Decoding only touches managed memory and the file system, so it can run on a worker thread.</summary>
    public sealed class DecodedVorbis
    {
        public byte[] Pcm = null!;
        public int PcmLength;
        public int SampleRate;
        public AudioChannels Channels;
        public TimeSpan Duration;
        public int TotalSamples;
    }

    /// <summary>Decode an OGG file to raw 16-bit PCM. Safe to call off the main thread (no audio hardware access).</summary>
    public static DecodedVorbis DecodeFile(string soundFilePath)
    {
        using FileStream stream = new FileStream(soundFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, FileBufferSize, FileOptions.SequentialScan);
        using VorbisReader vorbis_reader = new VorbisReader(stream, closeOnDispose: true);

        int channels = Math.Max(vorbis_reader.Channels, 1);
        int sample_rate = vorbis_reader.SampleRate;
        long total_samples = vorbis_reader.TotalSamples;
        TimeSpan duration = vorbis_reader.TotalTime;

        int chunk_values = DecodeChunkValues * channels;
        float[] float_buffer = new float[chunk_values];
        short[] cast_buffer = new short[chunk_values];
        byte[] byte_buffer = new byte[chunk_values * BytesPerSample];

        int capacity = 0;
        if (total_samples > 0 && total_samples <= int.MaxValue / (channels * BytesPerSample))
            capacity = (int)total_samples * channels * BytesPerSample;

        using MemoryStream pcm = new MemoryStream(capacity);
        int read_samples;
        while ((read_samples = vorbis_reader.ReadSamples(float_buffer, 0, chunk_values)) > 0)
        {
            OggStream.CastBuffer(float_buffer, cast_buffer, read_samples);
            int byte_count = read_samples * BytesPerSample;
            Buffer.BlockCopy(cast_buffer, 0, byte_buffer, 0, byte_count);
            pcm.Write(byte_buffer, 0, byte_count);
        }

        return new DecodedVorbis
        {
            Pcm = pcm.GetBuffer(),
            PcmLength = (int)pcm.Length,
            SampleRate = sample_rate,
            Channels = (AudioChannels)channels,
            Duration = duration,
            TotalSamples = (int)Math.Min(total_samples, int.MaxValue),
        };
    }

    /// <summary>Create the native backed effect from already decoded PCM. Safe off the main thread: PlatformInitializePcm only allocates/copies the RtapSpring buffer and does not touch the audio engine.</summary>
    public static SoundEffectVorbis FromDecoded(DecodedVorbis decoded)
    {
        var sound_effect = AccessTools.CreateInstance<SoundEffectVorbis>();
        Initialize_MI.Invoke(sound_effect, null);
        _duration_FI.SetValue(sound_effect, decoded.Duration);
        PlatformInitializePcm_MI.Invoke(sound_effect, [
            decoded.Pcm, 0, decoded.PcmLength, 16,
            decoded.SampleRate, decoded.Channels, 0,
            decoded.TotalSamples
        ]);

        return sound_effect;
    }

    public static SoundEffectVorbis CreateFromFilePath(string soundFilePath)
    {
        return FromDecoded(DecodeFile(soundFilePath));
    }
}
