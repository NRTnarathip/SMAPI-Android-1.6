#if SMAPI_FOR_ANDROID
using System;
using System.IO;
using Microsoft.Xna.Framework.Content;

namespace StardewModdingAPI.Framework.ContentManagers;

// Android-only overrides kept out of the upstream file so upstream merges stay clean.
internal sealed partial class ModContentManager
{
    /// <summary>Fix OpenStream not reading assets by absolute path on Android.</summary>
    protected override Stream OpenStream(string assetName)
    {
        try
        {
            assetName = assetName.Replace("//", "/");
            string externalAbsolutePath = Path.Combine(this.RootDirectory, assetName) + ".xnb";
            using FileStream stream = new(externalAbsolutePath, FileMode.Open, FileAccess.Read);
            MemoryStream destination = new();
            stream.CopyTo(destination);
            destination.Seek(0L, SeekOrigin.Begin);
            return destination;
        }
        catch (FileNotFoundException innerException)
        {
            throw new ContentLoadException("The content file was not found.", innerException);
        }
        catch (DirectoryNotFoundException innerException)
        {
            throw new ContentLoadException("The directory was not found.", innerException);
        }
        catch (Exception innerException)
        {
            throw new ContentLoadException("Opening stream error.", innerException);
        }
    }
}
#endif
