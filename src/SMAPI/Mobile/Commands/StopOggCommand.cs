#if SMAPI_FOR_ANDROID
using System.IO;
using StardewModdingAPI.Framework.Commands;
using StardewModdingAPI.Mobile.Audio;

namespace StardewModdingAPI.Mobile.Commands;

/// <summary>Android-only console command to stop the OGG clip started by <c>play_ogg</c>.</summary>
internal sealed class StopOggCommand : IInternalCommand
{
    /// <inheritdoc />
    public string Name { get; } = "stop_ogg";

    /// <inheritdoc />
    public string Description { get; } =
        """
        Stops the OGG clip started by 'play_ogg'.

        Usage: stop_ogg
        """;

    /// <inheritdoc />
    public void HandleCommand(string[] args, IMonitor monitor)
    {
        string? fileName = OggPlaybackSession.FileName;

        if (OggPlaybackSession.Stop())
            monitor.Log($"stop_ogg: stopped '{Path.GetFileName(fileName ?? "unknown")}'.", LogLevel.Info);
        else
            monitor.Log("stop_ogg: nothing is playing.", LogLevel.Info);
    }
}
#endif
