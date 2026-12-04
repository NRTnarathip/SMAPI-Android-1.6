#if SMAPI_FOR_ANDROID
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI.Events;
using StardewModdingAPI.Framework.Reflection;
using StardewModdingAPI.Mobile;
using StardewValley;
using StardewValley.Mods;

namespace StardewModdingAPI.Framework;

// Android-only SCore members kept in a partial file so upstream SCore.cs merges stay clean.
internal partial class SCore
{
    /// <summary>Simplifies access to private game code.</summary>
    public Reflector GetReflector => this.Reflection;

    /// <summary>Get the mod registry for the Android mod loader.</summary>
    public ModRegistry GetModRegistry() => this.ModRegistry;

    /// <summary>Get SMAPI's own monitor for the Android UI.</summary>
    public IMonitor SMAPIMonitor => this.LogManager.Monitor;

    /// <summary>Raised when the game finishes a render step in the draw loop.</summary>
    public delegate void OnRenderedStepDelegate(RenderSteps step, SpriteBatch spriteBatch, RenderTarget2D? renderTarget);

    /// <summary>Raised when the game finishes a render step in the draw loop.</summary>
    public static event OnRenderedStepDelegate? OnRenderedStepEvent;

    /// <summary>Raise the <see cref="OnRenderedStepEvent"/> event.</summary>
    internal static void RaiseRenderedStep(RenderSteps step, SpriteBatch spriteBatch, RenderTarget2D? renderTarget)
    {
        SCore.OnRenderedStepEvent?.Invoke(step, spriteBatch, renderTarget);
    }

    /// <summary>Wait for the Android mod loader to finish loading mods before running the game update loop.</summary>
    private void OnGameUpdateForModLoader(GameTime gameTime, Action runGameUpdate)
    {
        try
        {
            switch (AndroidModLoaderManager.CurrentStatus)
            {
                case AndroidModLoaderManager.LoadStatus.Starting:
                    AndroidModLoaderManager.TickUpdate();
                    break;

                case AndroidModLoaderManager.LoadStatus.LoadedAndNeedToConfirm:
                    Console.WriteLine("AndroidModLoader set status to LoadedConfirm");
                    AndroidModLoaderManager.CurrentStatus = AndroidModLoaderManager.LoadStatus.LoadedConfirm;
                    SGameRunner.Instance.OnGameUpdating = this.OnGameUpdateForContentLoaderAndroid;
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }

    /// <summary>Wait for the Android content loader to finish before running the normal game update loop.</summary>
    private void OnGameUpdateForContentLoaderAndroid(GameTime gameTime, Action runGameUpdate)
    {
        try
        {
            switch (AndroidContentLoaderManager.LoadState)
            {
                case AndroidContentLoaderManager.LoadStateEnum.None:
                case AndroidContentLoaderManager.LoadStateEnum.Loading:
                    AndroidContentLoaderManager.UpdateMoveNextLoadContent();
                    break;

                case AndroidContentLoaderManager.LoadStateEnum.Loaded:
                    Console.WriteLine("AndroidContentLoader set status to Loaded");
                    break;
            }

            if (Game1.activeClickableMenu != null)
            {
                AndroidModLoaderManager.StopLoggerToScreen();
                SGameRunner.Instance.OnGameUpdating = this.OnGameUpdating;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }
}
#endif
