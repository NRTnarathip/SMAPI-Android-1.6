#if SMAPI_FOR_ANDROID
using Android.App;

namespace StardewModdingAPI;

// Android-only constants kept in a partial file so upstream Constants.cs merges stay clean.
internal static partial class EarlyConstants
{
    /// <summary>The app's external files directory, which replaces the game's app-data folder on Android.</summary>
    public static string ExternalFilesDir { get; } = Application.Context.GetExternalFilesDir(null).AbsolutePath;

    /// <summary>The Android-specific patch number appended as the fourth version component.</summary>
    internal const string AndroidPatchNumber = "1";

    /// <summary>The SMAPI version reported to Android users, e.g. "4.5.2.1".</summary>
    internal const string RawApiVersionForAndroid = $"{EarlyConstants.RawApiVersion}.{EarlyConstants.AndroidPatchNumber}";
}

public static partial class Constants
{
    /// <summary>The SMAPI version including the Android patch build number.</summary>
    public static string ApiVersionForAndroid => EarlyConstants.RawApiVersionForAndroid;
}
#endif
