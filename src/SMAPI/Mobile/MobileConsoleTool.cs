using System.Threading.Channels;

namespace StardewModdingAPI.Mobile;

// using on mod Virtual keyboard
public static class MobileConsoleTool
{
    /// <summary>Queued console commands. Keeps only the newest line, and blocks readers with zero CPU while empty.</summary>
    private static readonly Channel<string> Lines = Channel.CreateBounded<string>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest }
    );

    public static void WriteLine(string line)
    {
        Lines.Writer.TryWrite(line ?? "");
    }

    public static string ReadLine()
    {
        return Lines.Reader.ReadAsync().AsTask().GetAwaiter().GetResult();
    }
}
