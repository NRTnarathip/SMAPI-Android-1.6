# Android — Audio cue loading (optimize startup)

อัปเดต: 2026-12-05
Branch: `sync/4.5.2` (fork อยู่บน SMAPI 4.5.2)
ไฟล์ที่เกี่ยวข้อง: `src/SMAPI/Mobile/Audio/CustomAudioCueModificationManager.cs`,
`src/SMAPI/Mobile/Audio/SoundEffectVorbis.cs`, `src/SMAPI/Mobile/AndroidSModHooks.cs`

เอกสารนี้บันทึกว่า **ทำไม cue modification ตอน startup ถึงช้า** และ **แก้อย่างไร**
อ่านก่อนแก้โค้ดใน `Mobile/Audio/` เพื่อไม่ให้ revert กลับไป decode บน main thread

---

## TL;DR

เดิม `Data/AudioChanges` ทุก entry (SVE มี ~37 cue) ถูก decode OGG ทั้งไฟล์บน main thread
ทีละ cue ทำให้เกิด hitch 4–74ms ต่อ cue (ForbiddenMaze = 52.97ms) และกิน main thread
รวม ~0.8 วินาทีขึ้นไปตอน startup

ตอนนี้แบ่งเป็น 2 เฟส:

1. **decode บน thread pool** (จำกัด concurrency 2) — อ่านไฟล์ + Vorbis → PCM
2. **attach บน main thread** — upload PCM ขึ้น OpenAL + `SetSound` + `AddCue`

ผลวัดบน POCO F3: attach ต่อ cue เหลือ **~0.02–0.45ms** (ตัวแรก 2.47ms จาก JIT),
37/37 cue โหลดสำเร็จ, ไม่มี error, เกมขึ้น title screen ปกติ

| cue | ก่อน | หลัง |
|---|---|---|
| ForbiddenMaze | 52.97ms | 0.02ms (attach) |
| ForbiddenMaze_Ambient | 50.68ms | 0.45ms |
| cue อื่น ๆ | 4–74ms | 0.01–0.08ms |

### v2 — Ridgeside Village (38 เพลง `StreamedVorbis: false`)

Ridgeside ตั้ง `StreamedVorbis: false` ทั้ง 38 เพลง ทำให้ยังต้อง decode PCM เต็มเพลง
แล้วสร้าง native `RtapSpring` (`Marshal.AllocHGlobal` + copy PCM + `rtap_spring_init`)
**บน main thread** → cue ละ ~10–60ms และกิน native memory รวม ~300–350MB

ตอนนี้ `.ogg` ที่ `Category: Music` ถูก stream อัตโนมัติ (เหมือน SVE) และย้ายการสร้าง
`SoundEffect`/RtapSpring ไป background ด้วย:

| cue | ก่อน | หลัง |
|---|---|---|
| Delighting (RSV, 1.45MB ogg) | 58.66ms | 0.04ms |
| cue RSV อื่น ๆ | ~10–60ms (upload) | 0.02–0.09ms |
| รวม 38 cue | หลายวินาที + hitch ต่อเนื่อง | 659ms (header reads, background) |

---

## อาการที่เจอ

log มีบรรทัดแบบนี้บ่อย ๆ ตอนเริ่มเกม:

```
[21:46:52 TRACE SMAPI] Done taskOnMainThread: 'Apply CueModify key: ...ForbiddenMaze...' in 52.9731ms
```

`Done taskOnMainThread` มาจาก `AndroidSModHooks.OnGameUpdating_TaskUpdate()` ซึ่งรัน task
บน main thread ทุกเฟรม โดยมี budget ~32ms/frame — แต่ cue เดียวใช้ 50ms+ จึงเกิน budget
และเกิด hitch ต่อเนื่องหลายเฟรมระหว่างโหลด

---

## โฟลว์เดิม (ก่อนแก้)

`CustomAudioCueModificationManager.ApplyAllCueModifications()`

```
foreach key in Data/AudioChanges:
    AndroidSModHooks.AddTaskRunOnMainThread(() => ApplyCueModification(key))
```

`ApplyCueModification(key)` → `SoundEffectVorbis.CreateFromFilePath(path)` ทำทั้งหมดบน main thread:

1. เปิด `FileStream` อ่าน OGG
2. จอง `float[]` ขนาด `TotalSamples × channels` **ทั้งเพลง**
3. จอง `short[]` ขนาดเท่ากัน
4. จอง `byte[]` ขนาด `×2`
5. `VorbisReader.ReadSamples()` decode ทั้งไฟล์
6. แปลง float → short → byte (`OggStream.CastBuffer` + `BlockCopy`)
7. `PlatformInitializePcm()` upload PCM ขึ้น OpenAL
8. `CueDefinition.SetSound()` + `SoundBank.AddCue()`

### ทำไมถึงกิน 50ms+

ค่าใช้จ่ายโตตามความยาวเพลง เพราะ:

- allocation 3 array ขนาดเท่า PCM ทั้งเพลง (ต้อง zero-init)
- decode Vorbis ทั้งไฟล์ (CPU)
- คัดลอก/แปลง sample ทั้งหมด
- upload PCM ทั้งก้อนขึ้น OpenAL

เพลงยาวอย่าง ForbiddenMaze จึงหนักกว่า SFX สั้น ๆ หลายเท่า
การจอง array 3 ก้อนพร้อมกันยังทำให้ GC/memory spike ตอน startup ด้วย

---

## โฟลว์ใหม่ (หลังแก้)

```
ApplyAllCueModifications()
  └─ queue main-thread task ต่อ key: PrepareCue(key)
        ├─ lookup cue / category / resolve path      (main thread, ถูกมาก)
        ├─ Task.Run → DecodeSlotAsync(slot) × N      (thread pool, gate = 2)
        │     ├─ .ogg + StreamedVorbis → อ่าน header อย่างเดียว (OggStreamSoundEffect)
        │     ├─ .ogg                  → DecodeFile() เป็น PCM (managed ล้วน)
        │     └─ .wav/อื่น ๆ           → ไม่ทำอะไร (ต้องรอ main thread)
        └─ เมื่อ decode ครบทุกไฟล์ของ key
              └─ queue main-thread task: AttachCue(ctx)
                    ├─ SoundEffectVorbis.FromDecoded()  (OpenAL upload)
                    ├─ SetSound() + OnModified + AddCue()
                    └─ cueLoadedDict.TryAdd()
```

### กฎความปลอดภัยของ thread (สำคัญ)

| งาน | รันที่ไหน | เหตุผล |
|---|---|---|
| อ่านไฟล์ + `VorbisReader` decode | thread pool | เป็น managed + file I/O ล้วน ไม่แตะ audio hardware |
| `OggStreamSoundEffect.CreateOggStreamFromFileName` | thread pool | อ่านแค่ OGG header ไม่สร้าง buffer |
| `SoundEffectVorbis.FromDecoded()` (`PlatformInitializePcm` → `RtapSpring`) | thread pool (ตั้งแต่ v2) | alloc/copy native buffer ของ instance เอง ไม่แตะ audio engine/OpenAL (ตรวจจาก decompile แล้ว) |
| `CueDefinition.SetSound` / `OnModified` / `SoundBank.AddCue` | **main thread เท่านั้น** | แตะ sound bank / audio engine state |
| `SoundEffect.FromFile` (.wav) | **main thread เท่านั้น** | สร้าง SoundEffect จริงผ่าน audio engine |

> `FromDecoded()` ย้ายมา background ได้ตั้งแต่ v2 เพราะ `PlatformInitializePcm` แค่สร้าง
> `RtapSpring` (malloc + copy + pointer init) — ถ้าเกมเวอร์ชันใหม่เปลี่ยนให้มันแตะ
> audio engine/OpenAL ให้ย้ายกลับ main thread ทันที

### รายละเอียดที่ควรรู้

- **Chunked decode**: `SoundEffectVorbis.DecodeFile()` อ่านทีละ 8,192 sample ลง buffer เล็ก ๆ
  แล้วเขียนต่อเข้า `MemoryStream` — ไม่จอง array ขนาดทั้งเพลง 3 ก้อนพร้อมกัน
- **File I/O**: `FileStream` buffer 64KB + `FileOptions.SequentialScan`
- **Concurrency**: `decodeGate` (`SemaphoreSlim(2)`) จำกัด PCM decode พร้อมกันเพื่อไม่ให้ memory พุ่ง;
  `streamGate` (`SemaphoreSlim(6)`) สำหรับ header read ที่เบากว่า
- **Auto-stream Music**: `.ogg` ที่ `Category == "Music"` ใช้ streaming path แม้มอดจะตั้ง
  `StreamedVorbis: false` (ปิดได้ด้วย `ForceStreamNonStreamedMusicOnAndroid`) — v2 ขึ้นไป
- **นับเสร็จสิ้น**: ใช้ `settledKeys` + `settledCueCount` นับทั้งสำเร็จและล้มเหลว
  เทียบกับ `totalCueCount`; ครบแล้วจึง `StopLoggerToScreen()` และตั้ง `loadStage = Loaded`
  (เดิมเทียบ `cueLoadedDict.Count == cueModificationData.Count` ซึ่งค้างได้ถ้ามีไฟล์เสีย)
- **Error ของไฟล์เดียว**: เก็บใน `CueFileSlot.Error` แล้ว log บน main thread ตอน attach
  (ไม่เรียก `Game1.log` จาก background thread)
- **Fallback**: `ApplyCueModification(string)` แบบ synchronous ยังคงอยู่
  เผื่อมี caller อื่นเรียกตรง ๆ นอก startup

---

## ผลวัดจริง

ทดสอบบน POCO F3 (Android 13, arm64) — Push DLL → Play Game → อ่าน `SMAPI-latest.txt`

- `Prepare CueModify`: 37 รายการ (~0.015–0.02ms ต่อรายการ)
- `Apply CueModify`: 37 รายการ (สูงสุด 2.47ms ครั้งแรก, ที่เหลือ < 0.5ms)
- ไม่มี `ERROR`, `Exception`, `Error loading sound`, `Warn!!` ใน log
- foreground เป็น `SMAPIActivity`, เกมขึ้น title screen ปกติ

---

## v2 — Ridgeside / non-streamed music (2026-12-05)

### ทำไม SVE เร็ว แต่ Ridgeside ช้า

- **SVE** ตั้ง `StreamedVorbis: true` ทั้ง 37 cue → ใช้ `OggStreamSoundEffect`
  ซึ่งอ่านแค่ OGG header ตอนโหลด (หลัง v1 ย้ายไป background แล้วจึงเร็วมาก)
- **Ridgeside** ตั้ง `StreamedVorbis: false` ทั้ง 38 cue → ต้อง decode PCM เต็มเพลง
  แล้วสร้าง `SoundEffect` ผ่าน `PlatformInitializePcm`

ในเกม Android (`Microsoft.Xna.Framework.Audio/SoundEffect.cs` + `RTAudioProcessing/RtapSpring.cs`
ของ decompile) `PlatformInitializePcm` ทำ:

```csharp
Spring = new RtapSpring(buffer, rtapFormat, sampleRate, blockAlignment);
// RtapSpring: Marshal.AllocHGlobal(data.Length) + Marshal.Copy + rtap_spring_init
```

นี่คือ native copy ของ PCM ทั้งเพลง + init reverb spring — ทำงานบน main thread เดิม
(`AttachCue`) จึงเป็นที่มาของ 58ms ต่อ cue (Delighting 1.45MB ogg → PCM หลาย MB)

### สิ่งที่เปลี่ยนใน v2

1. **Auto-stream เฉพาะ Category "Music"**
   - const `ForceStreamNonStreamedMusicOnAndroid` ใน `CustomAudioCueModificationManager`
   - `.ogg` ที่ `Category == "Music"` (case-insensitive) ใช้ streaming path แม้มอดจะตั้ง
     `StreamedVorbis: false` — ผลคือ RSV โหลดแค่ header, ไม่ decode และไม่กิน RAM ~350MB
   - ตั้ง const เป็น `false` เพื่อกลับไปใช้ flag ของมอดตามเดิม
2. **แยก gate สำหรับ header read**
   - `streamGate` = 6 (header read เบา) และ `decodeGate` = 2 (PCM decode หนัก/กิน memory)
3. **ย้ายการสร้าง `SoundEffect` (RtapSpring) ไป background**
   - `SoundEffectVorbis.FromDecoded()` ถูกเรียกใน `DecodeSlotAsync` ต่อจาก `DecodeFile()`
   - ปลอดภัยเพราะ `PlatformInitializePcm` ไม่แตะ OpenAL/audio engine — แค่ alloc/copy
     native buffer ของ instance ตัวเอง; main thread เหลือแค่ `SetSound` + `AddCue`
4. **Alias Id ซ้ำ**
   - ใน `ApplyAllCueModifications` สร้าง map `Id → key สุดท้าย`; key ที่ไม่ใช่ตัวสุดท้าย
     ถูก `Settle` แล้วข้าม → ผลลัพธ์ deterministic (last-wins) และไม่ decode/upload ซ้ำ
5. **Generation token**
   - `loadGeneration` เพิ่มทุกครั้งที่เริ่มโหลด; `DecodeSlotAsync`/`AttachCue`/`Settle`
     ของ generation เก่าจะถูกเพิกเฉย — กัน `Data/AudioChanges` reload ซ้อนระหว่าง decode
6. **Logger-to-screen ref guard**
   - reload ที่มา supersede load เดิมจะไม่เรียก `StartLoggerToScreen()` ซ้ำ
     (เดิม counter ไม่บาลานซ์และ overlay อาจค้างในเกม)

### ผลวัดจริง (POCO F3)

ทดสอบด้วย Ridgeside Village เปิด, SVE ถูกปิดด้วย `.` (dot-folder) จึงมี 38 cue:

- `Cue audio ready`: 38/38 เป็น `via stream` (ไม่มี `via pcm`)
- `Audio cue loading finished: 38 cues in 659.1ms` (header reads บน background)
- `Apply CueModify` สูงสุด 17.29ms (cue แรก, JIT/SetSound ครั้งแรก), 2.81ms, 1.02ms,
  ที่เหลือ < 0.1ms — เทียบกับ 58.66ms ของ Delighting เดิม
- `Prepare`/`Apply`/`Ready` ครบ 38, ไม่มี `ERROR`/`Exception`/`Error loading`/`Warn!!`
- เกมขึ้น title screen ปกติ; native heap ~166MB (ก่อนหน้านี้มี PCM ของ 38 เพลงค้างใน RtapSpring)
- เจอ log `Starting load cueModificationData...` สองครั้ง (Thai locale reload) —
  generation token จัดการให้ผลลัพธ์จากชุดเก่าถูกทิ้ง ไม่ double-attach

> หมายเหตุ: ยังต้องทดสอบด้วยหูว่าเพลง RSV เล่น/loop ถูกต้อง (stream path เดียวกับ SVE
> ที่ใช้งานอยู่แล้ว) และควรลองเปิด SVE + RSV พร้อมกันอีกรอบ

---

## Tuning / troubleshoot

- **อยากเร็วขึ้นอีก (music/stream)**: เพิ่ม `streamGate` จาก 6 (header reads) — ระวัง open file
  พร้อมกันมากเกินไป
- **อยากเร็วขึ้นอีก (non-streamed PCM)**: เพิ่ม `decodeGate` จาก 2 เป็น 3–4
  → decode เสร็จเร็วขึ้น แต่ memory ช่วงโหลดสูงขึ้น (1 แทร็กยาว ~ หลายสิบ MB)
- **เจอ audio พัง/เงียบ**: ตรวจว่าไม่มีใครย้าย `PlatformInitializePcm` / `AddCue` / `SoundEffect.FromFile`
  ออกจาก main thread
- **เจอ `Warn!! current task MainThread ... very long time`**: มี task อื่นบน main thread ช้า
  ไม่ใช่ decode แล้ว (ดูชื่อ task ใน log)
- **loading overlay ค้าง**: เช็กว่า `Settle()` ถูกเรียกครบทุก key
  (ทั้ง early-return ใน `PrepareCue` และ `finally` ใน `AttachCue`)
- **`Can't apply audio cue modification ...: sound bank isn't ready`**: `Game1.soundBank`
  ยังไม่พร้อมตอนเรียก — ปกติไม่เกิดเพราะ prepare ถูก queue หลัง startup

---

## Verification checklist (ก่อน merge/ส่งงาน)

- [ ] build `Android Release` + define `SMAPI_FOR_ANDROID` → 0 errors
- [ ] push DLL แล้วเล่นจริง: `Prepare`/`Apply CueModify` ครบทุก entry
- [ ] log ไม่มี error ใหม่ และเกมขึ้น title screen
- [ ] เปิด SVE (มี cue เยอะ) เพื่อทดสอบเคสจริง
- [ ] `git merge-tree --write-tree --name-only HEAD <upstream-tag>` ไม่มี conflict
  (ไฟล์ทั้งหมดอยู่ใน `src/SMAPI/Mobile/` ซึ่ง upstream ไม่มี)

---

## ไอเดียต่อยอด (ยังไม่ทำ)

- **Cache ตาม file path**: มีเคสไฟล์เดียวกันถูกอ้างหลาย cue
  (เช่น `SDV_Fireplace.ogg`, `CastleVillageOutpostAmbience.ogg`) — ปัจจุบัน decode ซ้ำ
  แต่ต้องระวัง semantics ของ `SoundEffect.AddDependency()` ถ้าจะแชร์ object
- **ย้าย `.wav` ไปเตรียมเป็น PCM ล่วงหน้าด้วย** เพื่อให้ attach เหลือแค่ upload
- **Time-sliced upload**: ถ้าเครื่องช้ามาก อาจแบ่ง upload หลายเฟรมตาม budget ของ `AndroidSModHooks`
