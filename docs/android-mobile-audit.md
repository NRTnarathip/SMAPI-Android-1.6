# SMAPI Android — Mobile audit & TODO

อัปเดต: 2026-12-05
Branch: `sync/4.5.2` (fork อยู่บน SMAPI 4.5.2 แล้ว)
ไฟล์นี้คือ backlog สำหรับงาน `src/SMAPI/Mobile/*` ที่ยังไม่ได้แก้/ทดสอบ
ทำทีละข้อได้ ไม่ต้องจบในวันเดียว — ติ๊กเมื่อทำ + ทดสอบบนเครื่องจริงแล้ว

## สถานะปัจจุบัน (baseline)

ทำเสร็จแล้ว:
- merge upstream 4.5.2 เข้า fork, build 0 errors
- แก้ startup crash: `ColorfulConsoleWriter` บังคับ `MonitorColorScheme.None` บน Android
- แก้ error masking ใน `Program.Main`
- แยกโค้ด Android เป็น `Constants.Android.cs`, `Monitor.Android.cs`, `SCore.Android.cs`, `ModContentManager.Android.cs`
- แยก build ออกจาก deploy, เพิ่ม `scripts/push-smapi.ps1`, อัปเดต `AGENTS.md`
- optimize audio cue loading: ย้าย OGG decode ออกจาก main thread → attach เหลือ ~0.02–0.45ms/cue
  และ v2: stream เพลง non-streamed อัตโนมัติ + ย้าย RtapSpring off-main → Ridgeside 38 cue
  เหลือ ~659ms (Delighting 58.66ms → 0.04ms)
  (ดู [android-audio-cue-loading.md](android-audio-cue-loading.md))
- ทดสอบจริง: boot title screen, โหลดเซฟ, 3 mods + Thai content pack, 0 error

ยังไม่ทดสอบ:
- มอดใหญ่ (SVE/Ridgeside ถูกปิดด้วย `.`), C# mods หลายตัว, multiplayer, split-screen
- GMCM config UI, `PatchMode.Mask`, input `Press()`, asset propagation รอบใหม่
- การเล่นยาว: นอน/เซฟ/ส่งของ/festival
- เครื่องอื่นนอก POCO F3 Android 13

## วิธี build + ทดสอบ (อ้าง `AGENTS.md`)

```powershell
# build
dotnet build src/SMAPI/SMAPI.csproj -c "Android Release" -p:Platform=ARM64 `
  -p:GamePath="$PWD\src\ReferenceAssemblies\Game" -p:CopyToGameFolder=false
# deploy DLL
.\scripts\push-smapi.ps1 -StopApp
```
แล้วใช้ mobile-mcp: Start App → Adb MCP Play Game → ตรวจ log ที่
`/storage/emulated/0/Android/data/abc.smapi.gameloader/files/ErrorLogs/SMAPI-latest.txt`

---

## P0 — บั๊กจริง / เสี่ยงข้อมูลหาย / กินเครื่อง

- [x] **`MobileConsoleTool.cs` busy-wait + lock ผิด** — แก้แล้ว (2026-12-05)
  - เปลี่ยนเป็น `Channel<string>` แบบ bounded(1) DropOldest: `WriteLine` = `TryWrite`, `ReadLine` = `ReadAsync` (block 0% CPU)
  - วัดก่อนแก้: thread console = 59.57 CPU-sec/60s (~99.3% ของ 1 คอร์, วิ่งบน CPU7 @2.46GHz)
  - วัดหลังแก้ (อยู่ในบ้านเหมือนกัน): ไม่มี thread ใด ~100%, process รวม 42.94 CPU-sec/60s (~71.6% ของ 1 คอร์)
  - คาดว่าประหยัด ~1 คอร์ต่อเนื่อง; ยังไม่ได้วัด mAh ตรง ๆ เพราะเครื่องต่อ USB ชาร์จอยู่และ sysfs ถูกจำกัดสิทธิ์
  - วัดจริงตอนถอด USB (หลังแก้, อยู่ในบ้าน, จอเปิด): Charge counter 2,959,011 → 2,900,886 µAh ใน 422s
    = ~496 mAh/h (~2.1 W), อุณหภูมิ 35.2 → 33.0 °C
  - A/B จริง (โค้ดเดิม vs ใหม่, อยู่ในบ้าน, ถอด USB, 7 นาทีเท่ากัน):
    - โค้ดเดิม (busy-wait): 93.24 mAh / 422s = **~796 mAh/h** (~3.3 W), temp 33.0 → 34.5 °C
    - โค้ดใหม่ (Channel): 60.04 mAh / 421s = **~514 mAh/h** (~2.1 W), temp 34.5 → 32.2 °C
    - ต่างกัน **~282 mAh/h (~35%) ≈ 1.17 W ≈ 7.4% แบต/ชั่วโมง** และอุณหภูมิไม่เพิ่ม
  - counter อัปเดตเป็นชุด ๆ ทุก ~1–2 นาที และตอนถอดมี calibration drop → ค่าประมาณ ±20%

- [ ] **`MobileInputTool.cs` ทิ้ง `setDown`**
  - `OverrideButton(sButton, setDown)` เรียก `input.OverrideButton(sButton, true)` ตลอด
  - แก้: ส่ง `setDown` จริง + เช็ก `Game1.input as SInputState` เป็น null
  - test: virtual keyboard กด/ปล่อยปุ่มแล้วไม่ค้าง

- [x] **Emergency save ถูกปิด** — ตั้งใจปิด (by design, 2026-12-05)
  - `AndroidPatcher.Disable_checkForAndLoadEmergencySave` (ปิด `TitleMenu.checkForAndLoadEmergencySave`)
  - `DisableSaveBackup.Prefix_emergencyBackup` (ปิด `Game1.emergencyBackup`)
  - เหตุผล: emergency save มีบั๊ก UI และทำเซฟเสียหายเมื่อใช้ร่วมกับ mod ที่แก้เซฟ (save editor ฯลฯ)
  - ไม่ต้องแก้: คงปิดไว้; จะเปิดคืนได้ก็ต่อเมื่อแก้บั๊ก UI/เซฟก่อน
  - ความเสี่ยงที่รับไว้: เกม crash ระหว่างเซฟแล้วไม่มี emergency save

- [ ] **`DisableSaveBackup.cs` ผูกกับ SpaceCore/FTM แบบไม่ชัดเจน**
  - `Init()` register `OnModLoaded` ของ SpaceCore + FarmTypeManager เท่านั้น
  - reflection field `_label`, `paddingY`, `options` ไม่มี null guard; แก้ข้อความ UI hardcoded
  - แก้: ตัดสินใจว่าจะปิด backup ทุกกรณีบน Android หรือตาม setting; ใส่ null guard + `TryPatch`
  - test: ไม่มี SpaceCore/FTM → พฤติกรรมต้องเหมือนมี

- [ ] **`AndroidLogger.cs` log spam**
  - Harmony prefix ของ `SaveGame.LogVerbose` → `Console.WriteLine` ทุกข้อความ
  - แก้: ลบทิ้ง หรือครอบ `#if DEBUG` / ใช้ `AndroidLogger.Log` ที่ gate ด้วย adb
  - test: เล่นปกติแล้วดู logcat ว่าไม่มีบรรทัด `Prefix_SaveGame_LogVerbose` ท่วม

## P1 — reliability / thread safety

- [ ] **`AndroidGameLoopManager.cs`**
  - `foreach (callback)` ไม่มี try/catch → hook ตัวเดียว throw ทำให้ update loop พัง/จอขาว
  - `Postfix_DoUpdate`: reflection `_accumulatedElapsedTime` ทุกเฟรม + `SGameRunner.instance` null ได้
  - แก้: try/catch ต่อ callback + cache `FieldInfo` + null guard; พิจารณา magic `0.15s` เป็น const
  - test: ใส่ callback ที่ throw แล้วเกมต้องไม่ตาย

- [ ] **`AndroidSModHooks.cs`**
  - `Queue<>` ใน `Register/Unregister` ไม่มี lock (คอมเมนต์บอก main-thread only แต่ไม่ enforce)
  - `StartTaskBackground` fire-and-forget; `#if false` debug block
  - `queueTaskNeedToStartOnMainThread` เป็น `ConcurrentQueue` แล้ว → `AddTaskRunOnMainThread`
    ถูกเรียกจาก background ได้ (audio cue loading ใช้อยู่ ดู [android-audio-cue-loading.md](android-audio-cue-loading.md))
  - `Register/Unregister` ยังต้องเรียกจาก main thread เท่านั้น
  - แก้: `ConcurrentQueue` หรือ lock; ลบ dead code
  - test: register/unregister ขณะเกมรัน

- [ ] **`AndroidModFixManager.cs`**
  - `AppDomain.AssemblyLoad` + `static Action<Assembly> OnModLoaded` ไม่มี unsubscribe
  - `Init()` เรียกซ้ำได้ → handler ซ้อน
  - dictionary หลายตัวไม่ thread-safe; `monitor` capture ตอน ctor
  - แก้: guard `Instance is not null`, ใช้ lock/ConcurrentDictionary, ซ่อน event
  - test: เรียก Init ซ้ำต้องไม่ double-patch

- [ ] **`GenericConfigMenuModFix.cs`**
  - `asm.GetType(...)`, `AccessTools.Method(...)`, `Get(...)` ไม่เช็ก null
  - subscribe `SCore.OnRenderedStepEvent` ทุกครั้งที่มอดโหลด (ซ้ำได้)
  - invoke reflection ทุกเฟรม
  - แก้: null guard + `TryPatch`, unsubscribe/guard flag
  - test: เปิด/ปิด GMCM แล้วเกมไม่ crash

- [ ] **`AndroidContentLoaderManager.cs`**
  - reflection field lookup ทุก get/set (`FinishedFirst*`) → cache `FieldInfo`
  - `SGame.LoadContentEnumerator` null ได้ → guard
  - `AfterLoadContent.Invoke` ไม่มี try/catch
  - `LoadState`/`FinishedCustomLoadContent` เป็น public mutable static ไม่มี lock
  - test: โหลดเซฟซ้ำ + เปลี่ยนภาษา

- [ ] **`AndroidSaveLoaderManager.cs`**
  - magic step `20/36/50` ผูกกับ internals เกม (เกมอัปเดตแล้วเพี้ยน)
  - `monitor` cast เป็น `Monitor` แล้ว NRE ได้
  - แก้: guard + รวมค่าคงที่/คอมเมนต์ที่มา; ถ้าเป็นไปได้ใช้ API ที่เสถียรกว่า
  - test: โหลดเซฟใหม่หลังเปลี่ยนเวอร์ชันเกม

- [ ] **`SaveBackupZip.cs`**
  - ถ้า compress ล้มเหลวครั้งแรก (เหลือ fallback dir) รอบถัดไปจะ log "Already backed up today" และไม่ retry
  - `Task.Run(...).ContinueWith(...)` ไม่ observe fault
  - แก้: แยก marker ว่า backup สำเร็จจริง, log fault
  - test: ทำให้ compress fail (เช่น path permission) แล้วเปิดใหม่

- [ ] **`AndroidMainThread.cs`**
  - `task.Wait()` ไม่มี fast-path เมื่ออยู่ main thread
  - exception ออกเป็น `AggregateException` เปลี่ยน behavior (เช่น `AssetDataForImage.PatchImage`)
  - `MainThread` null ก่อน `Init`
  - แก้: `if (IsOnMainThread) { callback(); return; }` + unwrap exception; guard null
  - test: call จากทั้ง main/background

- [ ] **`SMAPIActivityTool.ExitGame()`**
  - log แล้ว `throw;` → อาจ crash แทนออกเกม
  - แก้: ไม่ throw หลังสั่ง `Finish()` หรือจัดการ error ให้จบ
  - test: กดออกเกม/เรียก ExitGame

## P2 — code quality / merge

- [ ] ลบ `#if false` 6 บล็อก (AndroidSModHooks ×2, MobileFarmChooserPatcher, MapMethodToStaticMethodRewriter, AndroidGameLoopManager, SpriteBatcherOptimizer)
- [ ] ลบ commented-out code / debug `Console.WriteLine` ที่ไม่ใช้
- [ ] ลบ unused usings (`Android.Telecom`, `Iced.Intel`, `Java.Util`, static imports ฯลฯ)
- [ ] `Mods/*Fix.cs`: ทำ helper `TryPatch` + log warning แทน throw เมื่อ type/method หาย; ลดความพังเงียบเวลาเกมอัปเดต
- [ ] `AssetDataForImage.PatchImage` มี Android block ในไฟล์ upstream — พิจารณาย้ายเป็น hook/partial เพื่อลด conflict
- [ ] รวม magic number/string เป็น const (`0.15s`, loader steps, `K_fontScale`, ข้อความ UI)
- [ ] `VersionInfoMenu.Init()` ไม่มี guard การ subscribe ซ้ำ (ตอนนี้เรียกครั้งเดียวจาก `AndroidPatcher.Setup`)
- [ ] ตรวจ `MobileFarmChooserPatcher.cs` (ไฟล์ใหญ่สุด) และ `Optimize/SpriteBatcherOptimizer.cs` (unsafe pointer) ยังไม่รีวิวละเอียด

## เรื่อง merge-friendly (ทำทุกข้อ)

- โค้ด Android ใหม่ → `partial *.Android.cs` หรือ `src/SMAPI/Mobile/`
- แตะไฟล์ upstream → `#if SMAPI_FOR_ANDROID` + comment `// Android:` + diff สั้น
- ห้าม reformat/ย้าย using ในไฟล์ upstream
- ก่อน commit: `git diff <upstream-tag> -- <file>` และ `git merge-tree --write-tree --name-only HEAD <tag>`
- หลีกเลี่ยง `field` keyword (C#14) เพราะ SDK 9

## ไอเดียทดสอบรอบถัดไป

- เปิดมอดใหญ่ (SVE, Ridgeside) แล้วโหลดเซฟ/เข้าหมู่บ้าน
- ติดตั้ง GMCM แล้วเปิด config menu ของ SMAPI
- ทดสอบ virtual keyboard + `helper.Input.Press()`
- ทดสอบ asset propagation: map farmhouse/spouse room, เปลี่ยนภาษา, ภาพ farmer
- เล่น 1 วันในเกม: นอน, เซฟ, ส่งของ, เปิดเมนู
- วัด CPU/แบตระหว่าง idle title screen (โดยเฉพาะหลังแก้ `MobileConsoleTool`)
- ทดสอบเครื่อง Android เวอร์ชันอื่น/OEM อื่น
