using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI.Framework;
using StardewModdingAPI.Internal;
using StardewModdingAPI.Mobile.Facade;
using StardewValley;
using StardewValley.Audio;
using StardewValley.Extensions;

namespace StardewModdingAPI.Mobile.Audio;

[HarmonyPatch]
internal class CustomAudioCueModificationManager : AudioCueModificationManager
{
    /// <summary>
    /// Android: some mods (e.g. Ridgeside Village) ship long music tracks with <c>StreamedVorbis: false</c>,
    /// which forces a full PCM decode plus a native RtapSpring copy per track. Treat Music cues as
    /// streamed like SVE does; set this to false to restore the mod's original flag.
    /// </summary>
    const bool ForceStreamNonStreamedMusicOnAndroid = true;

    public enum LoadStage
    {
        None,
        Loading,
        Loaded,
    }
    public static CustomAudioCueModificationManager Instance { get; private set; }
    IMonitor monitor;
    public CustomAudioCueModificationManager()
    {
        Instance = this;
        this.monitor = SCore.Instance.SMAPIMonitor;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AudioCueModificationManager), nameof(OnStartup))]
    static bool Prefix_OnStartup()
    {
        Instance.MyStartUp();
        return false;
    }

    public LoadStage loadStage = LoadStage.None;

    void MyStartUp()
    {
        this.monitor.Log("Starting load cueModificationData...");
        this.cueModificationData = DataLoader.AudioChanges(Game1.content);
        this.ApplyAllCueModifications();
    }

    public override void ApplyAllCueModifications()
    {
        try
        {
            if (this.cueModificationData.Count == 0)
                return;

            int generation = Interlocked.Increment(ref this.loadGeneration);
            Volatile.Write(ref this.registeredGeneration, generation);

            //starting
            this.loadStage = LoadStage.Loading;
            if (!this.loggerToScreenActive)
            {
                this.loggerToScreenActive = true;
                AndroidModLoaderManager.StartLoggerToScreen();
            }
            AndroidGameLoopManager.RegisterOnGameUpdating(this.OnGameUpdating);

            this.totalCueCount = this.cueModificationData.Count;
            this.settledCueCount = 0;
            this.completionHandled = 0;
            this.loadStopwatch = Stopwatch.StartNew();
            lock (this.settledKeys)
            {
                this.settledKeys.Clear();
            }

            // Multiple AudioChanges keys can target the same cue Id. Apply only the last one, matching
            // the previous in-order synchronous behaviour, and skip the duplicate decode/upload work.
            Dictionary<string, string> lastKeyByCueId = new(StringComparer.Ordinal);
            foreach (string key in this.cueModificationData.Keys)
            {
                string cue_id = this.cueModificationData[key].Id;
                if (!string.IsNullOrEmpty(cue_id))
                    lastKeyByCueId[cue_id] = key;
            }

            foreach (string key in this.cueModificationData.Keys)
            {
                var item = this.cueModificationData[key];
                string displayName = $"Apply CueModify key: {key}, filePath[0]: {item.FilePaths?.FirstOrDefault()}";

                // Decoding a (sometimes multi-minute) OGG is CPU and allocation heavy, so only do the
                // cheap cue lookup on the main thread and let the thread pool decode the audio.
                AndroidSModHooks.AddTaskRunOnMainThread(() => this.PrepareCue(key, displayName, generation, lastKeyByCueId),
                    $"Prepare CueModify key: {key}, filePath[0]: {item.FilePaths?.FirstOrDefault()}");
            }
        }
        catch (Exception ex)
        {
            this.monitor.Log(ex.GetLogSummary(), LogLevel.Error);
        }
    }
    bool OnGameUpdating(GameTime time)
    {
        if (Volatile.Read(ref this.registeredGeneration) != Volatile.Read(ref this.loadGeneration))
            return false;

        if (Volatile.Read(ref this.settledCueCount) >= Volatile.Read(ref this.totalCueCount))
        {
            this.TryCompleteLoading();
            return false;
        }

        return true;
    }

    int loadGeneration;
    int registeredGeneration;
    int totalCueCount;
    int settledCueCount;
    int completionHandled;
    Stopwatch? loadStopwatch;
    bool loggerToScreenActive;
    readonly HashSet<string> settledKeys = new();

    void Settle(string key, int generation)
    {
        if (generation != Volatile.Read(ref this.loadGeneration))
            return;

        bool added;
        lock (this.settledKeys)
        {
            added = this.settledKeys.Add(key);
        }
        if (!added)
            return;

        if (Interlocked.Increment(ref this.settledCueCount) >= Volatile.Read(ref this.totalCueCount))
            this.TryCompleteLoading();
    }
    void TryCompleteLoading()
    {
        if (Interlocked.Exchange(ref this.completionHandled, 1) != 0)
            return;

        AndroidGameLoopManager.UnregisterOnGameUpdating(this.OnGameUpdating);
        if (this.loggerToScreenActive)
        {
            this.loggerToScreenActive = false;
            AndroidModLoaderManager.StopLoggerToScreen();
        }
        this.loadStage = LoadStage.Loaded;

        this.loadStopwatch?.Stop();
        if (this.loadStopwatch is not null)
            this.monitor.Log($"Audio cue loading finished: {this.totalCueCount} cues in {this.loadStopwatch.Elapsed.TotalMilliseconds:F1}ms", LogLevel.Trace);
    }

    ConcurrentDictionary<string, CueDefinition> cueLoadedDict = new();

    sealed class CueLoadContext
    {
        public string Key = null!;
        public string DisplayName = null!;
        public int Generation;
        public SoundBankWrapper SoundBankWrapper = null!;
        public CueDefinition Definition = null!;
        public int CategoryIndex;
        public bool IsModification;
        public bool Looped;
        public bool UseReverb;
        public bool HasFilePaths;
        public List<CueFileSlot> Slots = null!;
        public int RemainingFiles;
    }

    sealed class CueFileSlot
    {
        public string FilePath = null!;
        public bool IsVorbis;
        public bool StreamedVorbis;
        public SoundEffect? Ready;
        public bool Failed;
        public Exception? Error;
    }

    // Decoding is CPU bound; cap it so a handful of long tracks don't spike memory at once.
    static readonly SemaphoreSlim decodeGate = new(initialCount: 2);

    // Reading OGG headers is cheap, so allow more of them in parallel than full PCM decodes.
    static readonly SemaphoreSlim streamGate = new(initialCount: 6);

    /// <summary>Runs on the main thread: resolve the cue and schedule its file decoding off-thread.</summary>
    void PrepareCue(string key, string displayName, int generation, Dictionary<string, string> lastKeyByCueId)
    {
        if (generation != Volatile.Read(ref this.loadGeneration))
            return;

        CueLoadContext? ctx = null;
        try
        {
            if (!this.cueModificationData.TryGetValue(key, out var modification_data))
            {
                this.Settle(key, generation);
                return;
            }

            if (!string.IsNullOrEmpty(modification_data.Id)
                && lastKeyByCueId.TryGetValue(modification_data.Id, out string? winner)
                && winner != key)
            {
                // another key targets the same cue and is applied last
                this.Settle(key, generation);
                return;
            }

            var sound_bank_wrapper = Game1.soundBank as SoundBankWrapper;
            var sound_bank = sound_bank_wrapper?.GetSoundBank();
            if (sound_bank is null)
            {
                this.monitor.Log($"Can't apply audio cue modification '{key}': sound bank isn't ready.", LogLevel.Warn);
                this.Settle(key, generation);
                return;
            }

            bool is_modification = sound_bank.Exists(modification_data.Id);
            CueDefinition cue_definition = is_modification
                ? sound_bank.GetCueDefinition(modification_data.Id)
                : new CueDefinition { name = modification_data.Id };

            int category_index = Game1.audioEngine.IAudioEngine_GetCategoryIndex("Default");
            if (modification_data.Category != null)
                category_index = Game1.audioEngine.IAudioEngine_GetCategoryIndex(modification_data.Category);

            ctx = new CueLoadContext
            {
                Key = key,
                DisplayName = displayName,
                Generation = generation,
                SoundBankWrapper = sound_bank_wrapper,
                Definition = cue_definition,
                CategoryIndex = category_index,
                IsModification = is_modification,
                Looped = modification_data.Looped,
                UseReverb = modification_data.UseReverb,
                HasFilePaths = modification_data.FilePaths != null,
                Slots = new List<CueFileSlot>(),
            };

            if (modification_data.FilePaths != null)
            {
                foreach (string path in modification_data.FilePaths)
                {
                    string file_path;
                    try
                    {
                        file_path = this.GetFilePath(path);
                    }
                    catch (Exception ex)
                    {
                        ctx.Slots.Add(new CueFileSlot { FilePath = path, Failed = true, Error = ex });
                        continue;
                    }

                    bool is_vorbis = Path.GetExtension(file_path).EqualsIgnoreCase(".ogg");
                    ctx.Slots.Add(new CueFileSlot
                    {
                        FilePath = file_path,
                        IsVorbis = is_vorbis,
                        StreamedVorbis = is_vorbis
                            && (modification_data.StreamedVorbis
                                || (ForceStreamNonStreamedMusicOnAndroid && IsMusicCategory(modification_data.Category))),
                    });
                }
            }

            int pending_files = ctx.Slots.Count(slot => !slot.Failed);
            if (pending_files == 0)
            {
                // no file work to do: attach the cue right away
                this.AttachCue(ctx);
                return;
            }

            ctx.RemainingFiles = pending_files;
            foreach (CueFileSlot slot in ctx.Slots)
            {
                if (slot.Failed)
                    continue;

                _ = Task.Run(() => this.DecodeSlotAsync(ctx, slot));
            }
        }
        catch (Exception ex)
        {
            this.monitor.Log(ex.GetLogSummary(), LogLevel.Error);
            this.Settle(ctx?.Key ?? key, generation);
        }
    }

    static bool IsMusicCategory(string? category)
        => category is not null && category.Equals("Music", StringComparison.OrdinalIgnoreCase);

    /// <summary>Runs on the thread pool: decode one file into memory, without touching the audio hardware.</summary>
    async Task DecodeSlotAsync(CueLoadContext ctx, CueFileSlot slot)
    {
        try
        {
            if (ctx.Generation != Volatile.Read(ref this.loadGeneration))
                return;

            SemaphoreSlim? gate = slot.StreamedVorbis ? streamGate : (slot.IsVorbis ? decodeGate : null);
            if (gate is null)
            {
                // .wav and other formats need the audio engine, so create them on the main thread
                return;
            }

            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (ctx.Generation != Volatile.Read(ref this.loadGeneration))
                    return;

                var stopwatch = Stopwatch.StartNew();
                string mode;
                string detail;

                if (slot.StreamedVorbis)
                {
                    // streaming only reads the OGG headers, no audio hardware involved
                    slot.Ready = OggStreamSoundEffect.CreateOggStreamFromFileName(slot.FilePath);
                    mode = "stream";
                    detail = $"{new FileInfo(slot.FilePath).Length / 1024} KB";
                }
                else
                {
                    // PlatformInitializePcm only allocates/copies the native RtapSpring buffer, so the
                    // whole decode + SoundEffect creation can run here instead of on the main thread.
                    var decoded = SoundEffectVorbis.DecodeFile(slot.FilePath);
                    slot.Ready = SoundEffectVorbis.FromDecoded(decoded);
                    mode = "pcm";
                    detail = $"{decoded.Duration.TotalSeconds:F1}s, PCM {decoded.PcmLength / (1024f * 1024f):F1} MB";
                }

                stopwatch.Stop();
                this.monitor.Log($"Cue audio ready: '{slot.FilePath}' ({detail}) via {mode} in {stopwatch.Elapsed.TotalMilliseconds:F1}ms", LogLevel.Trace);
            }
            finally
            {
                gate.Release();
            }
        }
        catch (Exception ex)
        {
            slot.Failed = true;
            slot.Error = ex;
        }
        finally
        {
            if (Interlocked.Decrement(ref ctx.RemainingFiles) == 0)
                _ = AndroidSModHooks.AddTaskRunOnMainThread(() => this.AttachCue(ctx), ctx.DisplayName);
        }
    }

    /// <summary>Runs on the main thread: register the already prepared sound effects in the sound bank.</summary>
    void AttachCue(CueLoadContext ctx)
    {
        if (ctx.Generation != Volatile.Read(ref this.loadGeneration))
            return;

        try
        {
            var sound_bank = ctx.SoundBankWrapper.GetSoundBank();
            List<SoundEffect> effects = new(ctx.Slots.Count);

            foreach (CueFileSlot slot in ctx.Slots)
            {
                if (slot.Failed)
                {
                    Game1.log.Error("Error loading sound: " + slot.FilePath, slot.Error);
                    continue;
                }

                try
                {
                    SoundEffect? sound_effect = slot.Ready;
                    if (sound_effect is null)
                    {
                        if (slot.IsVorbis)
                        {
                            Game1.log.Error("Error loading sound: " + slot.FilePath, new InvalidOperationException("The OGG file was not prepared."));
                            continue;
                        }

                        sound_effect = SoundEffect.FromFile(slot.FilePath);
                    }

                    effects.Add(sound_effect);
                }
                catch (Exception e)
                {
                    Game1.log.Error("Error loading sound: " + slot.FilePath, e);
                }
            }

            if (ctx.HasFilePaths)
            {
                ctx.Definition.SetSound(effects.ToArray(), ctx.CategoryIndex, ctx.Looped, ctx.UseReverb);
                if (ctx.IsModification)
                {
                    ctx.Definition.OnModified?.Invoke();
                }
            }
            sound_bank.AddCue(ctx.Definition);
            //successfully
            this.cueLoadedDict.TryAdd(ctx.Key, ctx.Definition);
        }
        catch (NoAudioHardwareException)
        {
            Game1.log.Warn("Can't apply modifications for audio cue '" + ctx.Key + "' because there's no audio hardware available.");
        }
        catch (Exception ex)
        {
            this.monitor.Log(ex.ToString(), LogLevel.Error);
        }
        finally
        {
            this.Settle(ctx.Key, ctx.Generation);
        }
    }

    public override void ApplyCueModification(string key)
    {
        try
        {
            var cueModificationData = this.cueModificationData;
            if (!cueModificationData.TryGetValue(key, out var modification_data))
            {
                return;
            }

            bool is_modification = false;
            int category_index = Game1.audioEngine.IAudioEngine_GetCategoryIndex("Default");
            CueDefinition cue_definition;
            var soundBankWrapper = Game1.soundBank as SoundBankWrapper;
            var soundBank = soundBankWrapper.GetSoundBank();

            if (soundBank.Exists(modification_data.Id))
            {
                cue_definition = soundBank.GetCueDefinition(modification_data.Id);
                is_modification = true;
            }
            else
            {
                cue_definition = new CueDefinition();
                cue_definition.name = modification_data.Id;
            }
            if (modification_data.Category != null)
            {
                category_index = Game1.audioEngine.IAudioEngine_GetCategoryIndex(modification_data.Category);
            }
            if (modification_data.FilePaths != null)
            {
                SoundEffect[] effects = new SoundEffect[modification_data.FilePaths.Count];
                for (int i = 0; i < modification_data.FilePaths.Count; i++)
                {
                    string file_path = this.GetFilePath(modification_data.FilePaths[i]);
                    bool vorbis = Path.GetExtension(file_path).EqualsIgnoreCase(".ogg");
                    bool use_stream = vorbis
                        && (modification_data.StreamedVorbis
                            || (ForceStreamNonStreamedMusicOnAndroid && IsMusicCategory(modification_data.Category)));
                    int invalid_sounds = 0;
                    try
                    {
                        SoundEffect sound_effect;
                        //.ogg file & streaming
                        if (use_stream)
                        {
                            sound_effect = OggStreamSoundEffect.CreateOggStreamFromFileName(file_path);
                        }
                        //.ogg file
                        else if (vorbis)
                        {
                            sound_effect = SoundEffectVorbis.CreateFromFilePath(file_path);
                        }
                        //general file such as .wav
                        else
                        {
                            sound_effect = SoundEffect.FromFile(file_path);
                        }

                        effects[i - invalid_sounds] = sound_effect;
                    }
                    catch (Exception e)
                    {
                        Game1.log.Error("Error loading sound: " + file_path, e);
                        invalid_sounds++;
                    }
                    if (invalid_sounds > 0)
                    {
                        Array.Resize(ref effects, effects.Length - invalid_sounds);
                    }
                }
                cue_definition.SetSound(effects, category_index, modification_data.Looped, modification_data.UseReverb);
                if (is_modification)
                {
                    cue_definition.OnModified?.Invoke();
                }
            }
            soundBank.AddCue(cue_definition);
            //successfully
            this.cueLoadedDict.TryAdd(key, cue_definition);
        }
        catch (NoAudioHardwareException)
        {
            Game1.log.Warn("Can't apply modifications for audio cue '" + key + "' because there's no audio hardware available.");
        }
        catch (Exception ex)
        {
            this.monitor.Log(ex.ToString(), LogLevel.Error);
        }
    }
}
