#if SMAPI_FOR_ANDROID
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using StardewModdingAPI.Framework;

namespace StardewModdingAPI.Mobile.Adb;

/// <summary>
/// A developer bridge that lets the ADB shell push SMAPI console commands into the running game.
///
/// <para>
/// SMAPI is a runtime-loaded library, so it can't declare its own <c>BroadcastReceiver</c>
/// (the Java peer class wouldn't exist in the installed APK). Instead the bridge watches a command
/// file and feeds each new line into the normal SMAPI console queue:
/// </para>
/// <code>
/// adb shell "echo 'play_ogg FallInRidgeside' &gt;&gt; /storage/emulated/0/Android/data/abc.smapi.gameloader/files/adb-commands.txt"
/// </code>
/// <para>Use <c>scripts/smapi-adb.sh</c> / <c>scripts/smapi-adb.ps1</c> to avoid typing the path.</para>
/// </summary>
internal static class SmapiAdbBridge
{
    /*********
    ** Fields
    *********/
    /// <summary>The logcat tag used by the bridge.</summary>
    public const string LogTag = "SMAPI-AdbBridge";

    /// <summary>The file that queues one console command per line.</summary>
    public const string CommandFileName = "adb-commands.txt";

    /// <summary>Minimum time between queue checks, to keep per-frame file I/O negligible.</summary>
    private const int PollIntervalMilliseconds = 100;

    /// <summary>Whether the poller has been registered.</summary>
    private static bool IsInitialized;

    /// <summary>How many bytes of the command file have already been consumed.</summary>
    private static long ReadOffset;

    /// <summary>Throttles the file check.</summary>
    private static readonly Stopwatch PollTimer = Stopwatch.StartNew();


    /*********
    ** Accessors
    *********/
    /// <summary>The full path of the command queue file.</summary>
    public static string CommandFilePath => Path.Combine(EarlyConstants.ExternalFilesDir, CommandFileName);


    /*********
    ** Public methods
    *********/
    /// <summary>Start watching the command file. Safe to call multiple times.</summary>
    public static void Initialize()
    {
        if (IsInitialized)
            return;
        IsInitialized = true;

        try
        {
            // start from an empty queue so commands left over from a previous launch aren't replayed
            File.WriteAllText(CommandFilePath, string.Empty);
            ReadOffset = 0;

            AndroidGameLoopManager.RegisterOnGameUpdating(OnGameUpdating);
            Android.Util.Log.Info(LogTag, $"Watching '{CommandFilePath}' for console commands.");
            SCore.Instance?.SMAPIMonitor.Log($"ADB command bridge watching '{CommandFilePath}'.", LogLevel.Trace);
        }
        catch (Exception ex)
        {
            Android.Util.Log.Error(LogTag, "Failed to start the command bridge: " + ex);
            SCore.Instance?.SMAPIMonitor.Log($"Failed to start the ADB command bridge: {ex.Message}", LogLevel.Warn);
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Called on the main thread every game tick; consumes new command lines.</summary>
    /// <param name="gameTime">The game timing state.</param>
    /// <returns>Always false, so the normal game update still runs.</returns>
    private static bool OnGameUpdating(GameTime gameTime)
    {
        if (PollTimer.ElapsedMilliseconds < PollIntervalMilliseconds)
            return false;

        PollTimer.Restart();
        PollCommands();
        return false;
    }

    /// <summary>Read and dispatch any complete lines appended to the command file.</summary>
    private static void PollCommands()
    {
        try
        {
            FileInfo file = new(CommandFilePath);
            if (!file.Exists)
            {
                ReadOffset = 0;
                return;
            }

            // handle the file being truncated/cleared
            if (file.Length < ReadOffset)
                ReadOffset = 0;

            if (file.Length == ReadOffset)
                return;

            using FileStream stream = new(CommandFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            stream.Seek(ReadOffset, SeekOrigin.Begin);

            string text;
            using (StreamReader reader = new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
                text = reader.ReadToEnd();

            // only consume complete lines; leave a trailing partial line for the next poll
            int lastNewline = text.LastIndexOf('\n');
            if (lastNewline < 0)
                return;

            string complete = text[..(lastNewline + 1)];
            ReadOffset += Encoding.UTF8.GetByteCount(complete);

            foreach (string rawLine in complete.Split('\n'))
            {
                string? command = NormalizeCommand(rawLine);
                if (string.IsNullOrWhiteSpace(command))
                    continue;

                MobileCommandTool.SendCommand(command);
                SCore.Instance?.SMAPIMonitor.Log($"ADB command bridge: queued '{command}'.", LogLevel.Trace);
            }
        }
        catch (Exception ex)
        {
            SCore.Instance?.SMAPIMonitor.Log($"ADB command bridge failed to read the queue: {ex}", LogLevel.Error);
        }
    }

    /// <summary>Strip an optional spoken-style prefix like <c>SMAPIAdb command</c> and trailing CR.</summary>
    /// <param name="raw">The raw command text.</param>
    private static string? NormalizeCommand(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return raw;

        string command = raw.Trim();
        if (command.StartsWith("SMAPIAdb ", StringComparison.OrdinalIgnoreCase))
            command = command["SMAPIAdb ".Length..].TrimStart();
        if (command.StartsWith("command ", StringComparison.OrdinalIgnoreCase))
            command = command["command ".Length..].TrimStart();

        return command;
    }
}
#endif
