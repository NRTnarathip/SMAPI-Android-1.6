#if SMAPI_FOR_ANDROID
using System;
using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI.Mobile.Facade;
using StardewValley;

namespace StardewModdingAPI.Mobile.Audio;

/// <summary>
/// Owns the single streamed OGG clip started by the audio test commands (<c>play_ogg</c> / <c>stop_ogg</c>).
/// Only one test clip plays at a time; starting a new one stops the previous one.
/// </summary>
internal static class OggPlaybackSession
{
    /*********
    ** Fields
    *********/
    /// <summary>The instance currently playing, if any.</summary>
    private static SoundEffectInstance? Instance;

    /// <summary>The stream backing <see cref="Instance"/>.</summary>
    private static OggStreamSoundEffect? Effect;


    /*********
    ** Accessors
    *********/
    /// <summary>Whether a test clip is currently playing.</summary>
    public static bool IsPlaying => Instance is not null;

    /// <summary>The file name of the clip currently playing, if any.</summary>
    public static string? FileName => Effect?.FileName;


    /*********
    ** Public methods
    *********/
    /// <summary>Stop any current clip and start streaming the given OGG file.</summary>
    /// <param name="path">The absolute OGG file path.</param>
    /// <param name="loop">Whether to keep repeating until stopped.</param>
    /// <returns>The stream that was started.</returns>
    public static OggStreamSoundEffect Play(string path, bool loop)
    {
        Stop();

        // avoid overlapping the title/location music so the test track is easy to judge
        Game1.stopMusicTrack(StardewValley.GameData.MusicContext.Default);

        OggStreamSoundEffect effect = OggStreamSoundEffect.CreateOggStreamFromFileName(path);
        SoundEffectInstance instance = effect.GetPooledInstance(false)
            ?? throw new InvalidOperationException("No audio instance is available.");

        try
        {
            // the stream thread re-seeks while LoopCount >= 255
            if (loop)
                instance.LoopCount = 255u;

            instance.Volume = 1f;
            instance.Play();
        }
        catch
        {
            try { instance.Dispose(); } catch { /* already disposed */ }
            throw;
        }

        Instance = instance;
        Effect = effect;
        return effect;
    }

    /// <summary>Stop the current clip, if any.</summary>
    /// <returns>Whether a clip was playing.</returns>
    public static bool Stop()
    {
        SoundEffectInstance? instance = Instance;
        Instance = null;
        Effect = null; // the stream thread keeps the effect alive until it stops

        if (instance is null)
            return false;

        try
        {
            instance.Stop();
        }
        catch
        {
            // already stopped/disposed
        }

        try
        {
            instance.Dispose();
        }
        catch
        {
            // already disposed
        }

        return true;
    }
}
#endif
