#if SMAPI_FOR_ANDROID
using System;
using StardewModdingAPI.Internal.ConsoleWriting;

namespace StardewModdingAPI.Framework;

// Android-only log hooks kept in a partial file so upstream Monitor.cs merges stay clean.
internal partial class Monitor
{
    /// <summary>Guards the Android log callback.</summary>
    internal static readonly object AndroidLogLock = new();

    /// <summary>The callbacks which receive log lines on Android.</summary>
    private static Action<ConsoleLogLevel, string>? AndroidLogCallback;

    /// <summary>Add a callback which receives each log line.</summary>
    internal static void RegisterOnLogImpl(Action<ConsoleLogLevel, string> callback)
    {
        lock (Monitor.AndroidLogLock)
        {
            Monitor.AndroidLogCallback += callback;
        }
    }

    /// <summary>Remove a log callback.</summary>
    internal static void UnregisterOnLogImpl(Action<ConsoleLogLevel, string> callback)
    {
        lock (Monitor.AndroidLogLock)
        {
            Monitor.AndroidLogCallback -= callback;
        }
    }
}
#endif
