# AGENTS.md — SMAPI Android

Fork ของ [Pathoschild/SMAPI](https://github.com/Pathoschild/SMAPI) ที่ทำให้ SMAPI รันบน Android
(current base: **SMAPI 4.5.2**, merge 2026-12-05) ใช้คู่กับ launcher แยกที่
`../SMAPI-Android-Launcher` (`abc.smapi.gameloader`)

ไฟล์นี้คือคู่มือสำหรับ AI agent: build, อัปโหลดไปเครื่อง, รันเกม, อ่าน log, และ merge upstream
โดยไม่ทำให้ fork เละอีก

## Non-negotiables

- Target: **`net9.0-android35.0`, ARM64, 64-bit เท่านั้น** — อย่าเปลี่ยน TFM, platform หรือเพิ่ม 32-bit
- ต้อง build ด้วย config ที่ define `SMAPI_FOR_ANDROID`: **`Android Debug` หรือ `Android Release`**
  (config `Debug`/`Release` เปล่า ๆ ไม่ define แล้วจะได้ PC build)
- อย่าแตะ `src/ReferenceAssemblies/`, `build/0Harmony.dll`, `SharedLibs` ของ launcher — เป็น binary ที่ pin ไว้
- อย่าใช้ Visual Studio debug / hot reload / `dotnet watch` กับงานนี้
- ห้าม commit/push เว้นแต่ผู้ใช้สั่ง
- ห้ามลบ/ล้างข้อมูลบนเครื่อง (`pm clear`, `rm -rf Mods`, `rm -rf Saves`) เว้นแต่สั่งชัดเจน
- เกมที่ทดสอบต้องเป็น Stardew Valley จาก Play Store (launcher ตรวจอยู่แล้ว)
- **ทุกโค้ดที่แก้ต้อง merge-friendly** — ต้องทำให้ `git merge <upstream-tag>` ครั้งต่อไป conflict น้อยที่สุด
  และ patch/update รุ่นถัดไปอัปเดตได้ (รายละเอียดใน § กฎ merge-friendly ด้านล่าง)

## โครงสร้างที่ต้องรู้

| อะไร | ที่อยู่ |
|---|---|
| SMAPI runtime | `src/SMAPI/` |
| Toolkit | `src/SMAPI.Toolkit/` |
| Shared internal | `src/SMAPI.Internal/` |
| Reference assemblies | `src/ReferenceAssemblies/` — `MonoMod/` pin ใน git, `Game/` เป็น fallback (gitignore) |
| Android-only code | `src/SMAPI/Mobile/` +ไฟล์ `*.Android.cs` |
| Packer (สร้าง zip) | `src/PackSMAPIZip/` |
| Solution หลัก | `src/SMAPI-Android.slnx` |
| Build output | `src/SMAPI/bin/Arm64/Android Release/` |
| Launcher + docs | `../SMAPI-Android-Launcher/` |

**ข้อตกลงโค้ด Android:** ของที่แตะเฉพาะ Android ให้อยู่ใน
`#if SMAPI_FOR_ANDROID` หรือไฟล์ `partial class` ชื่อ `*.Android.cs`
(`Constants.Android.cs`, `Monitor.Android.cs`, `SCore.Android.cs`, `ModContentManager.Android.cs`)
— อย่าแก้ไฟล์ upstream ตรง ๆ ถ้าเลี่ยงได้ เพื่อให้ merge รุ่นถัดไปไม่ conflict

## กฎ merge-friendly (สำคัญ — ใช้ทุกครั้งที่แก้โค้ด)

เป้าหมาย: `git merge <upstream-tag>` ครั้งต่อไปต้องมี conflict น้อยที่สุด และ patch รุ่นถัดไป
อัปเดตทับได้ง่าย ถ้าโค้ดที่เขียนทำให้ merge ยากขึ้น ให้ถือว่ายังไม่เสร็จ

1. **สร้างไฟล์ใหม่ก่อนแก้ไฟล์ upstream**
   - ฟีเจอร์/override ใหม่ → `partial class` ใน `*.Android.cs` หรือ helper ใน `src/SMAPI/Mobile/`
   - เพิ่ม member ใหม่ใน `partial` ไม่ต้องแตะไฟล์ upstream เลย
2. **ถ้าจำเป็นต้องแตะไฟล์ upstream จริง ๆ**
   - ครอบด้วย `#if SMAPI_FOR_ANDROID` ให้เล็กที่สุด
   - ใส่ comment `// Android: <เหตุผล>` บรรทัดเดียว
   - เป็น hook/if-block 1–3 บรรทัด ไม่ rewrite ทั้ง method
   - อย่าเปลี่ยน signature เดิม; เพิ่ม overload/method ใหม่ถ้าต้องรองรับ Android
3. **ห้าม** reformat, reorder, แก้ whitespace, ลบ/เรียง `using` ในไฟล์ upstream — สร้าง conflict ฟรี
4. **ห้าม** แก้ behavior กลางแบบไม่มี guard; เปลี่ยนผ่าน `#if`, partial, หรือ hook เท่านั้น
5. **ไฟล์ใหม่** ต้อง compile ทั้ง build ปกติ; ถ้า Android-only ให้ครอบ `#if SMAPI_FOR_ANDROID`
6. **ห้าม** syntax ที่ compiler รุ่นนี้ไม่รองรับ เช่น `field` keyword (C#14) กับ SDK 9
7. **ห้าม** commit build output/binary ที่ generate ขึ้น: `bin/`, `obj/`,
   `src/ReferenceAssemblies/Game/smapi-internal/` (build ด้วย `-p:CopyToGameFolder=false`)
8. **ก่อน commit ตรวจ 3 อย่าง**
   - `git diff <upstream-tag> -- <ไฟล์ที่แก้>` มีเฉพาะส่วนที่จำเป็นจริง
   - ไฟล์ upstream ที่แตะมี delta น้อย (เกิน ~10 บรรทัดให้ย้ายไปไฟล์ Android แทน)
   - เพิ่มไฟล์ `*.Android.cs` ใหม่แล้ว อัปเดตรายการใน § นี้
9. **ทดสอบ merge ได้** ด้วย `git merge-tree --write-tree --name-only HEAD <upstream-tag>`
   ก่อนส่งงาน — ถ้ามี conflict ใหม่ที่เราเป็นคนก่อ ให้แก้โครงสร้างโค้ดแทนการฝืน patch

---

## Skill: Build

### Compile-only (เร็ว, ใช้เช็กโค้ด)

```powershell
cd "C:\Users\narat\Desktop\Stardew Valley Android\SMAPI-Android-1.6"
dotnet build src/SMAPI/SMAPI.csproj -t:Compile `
  -c "Android Release" -p:Platform=ARM64 `
  -p:GamePath="$PWD\src\ReferenceAssemblies\Game" -p:CopyToGameFolder=false --nologo
```

- เกณฑ์ผ่าน: `0 Error(s)`
- `-t:Compile` เร็วที่สุดและไม่แตะเครื่อง (ใช้เช็กโค้ด)
- `GamePath`/`CopyToGameFolder` มี default ใน `Directory.Build.props` แล้ว
  (`GamePath` = `..\Assemblies-1.6.15.3` ถ้ามี ไม่งั้น `src\ReferenceAssemblies\Game`; `CopyToGameFolder=false`)
  — `-p:GamePath=`/`-p:CopyToGameFolder=` ใส่หรือไม่ใส่ก็ได้ ใช้เมื่อต้องการ override
- ถ้าใช้ Git Bash ให้เปลี่ยน `$PWD\src\ReferenceAssemblies\Game` เป็น `"$(pwd)/src/ReferenceAssemblies/Game"`
- build **ไม่ deploy ลงเครื่อง** — แยกขั้นตอน deploy/test ไปใช้ Skill ด้านล่าง

### Build เต็ม (ได้ DLL พร้อม push)

```powershell
dotnet build src/SMAPI/SMAPI.csproj `
  -c "Android Release" -p:Platform=ARM64 `
  -p:GamePath="$PWD\src\ReferenceAssemblies\Game" -p:CopyToGameFolder=false --nologo
```

- auto-detect game path ไม่ต้องพึ่งแล้ว: default มาจาก `Directory.Build.props`
  (`..\Assemblies-1.6.15.3` ถ้ามี ไม่งั้น `src\ReferenceAssemblies\Game`); override ด้วย `-p:GamePath=...` ได้
- `Directory.Build.props` ตั้ง `CopyToGameFolder=false` ไว้แล้ว: กัน `deploy-local-smapi.targets`
  copy build output ทับ `src/ReferenceAssemblies/Game/smapi-internal/` (ทำให้ git dirty)
- Output: `src/SMAPI/bin/Arm64/Android Release/StardewModdingAPI.dll`
- CLI build ไม่ deploy (ไม่พึ่งเครื่อง/adb); Visual Studio จะ auto deploy หลัง build — ดู § Skill: Deploy

### Pack zip สำหรับแจก/ติดตั้งผ่าน launcher

```powershell
cd src/PackSMAPIZip/bin/Release/net8.0
.\PackSMAPIZip.exe
```

- โปรแกรมใช้ `Directory.GetCurrentDirectory()` ไล่ขึ้น 4 ระดับไปหา `src/SMAPI/bin/Arm64/Android Release`
  **ต้องรันจากโฟลเดอร์ output ของ PackSMAPIZip** (หรือใช้ shortcut `PackSMAPIZip BinOutput.lnk`)
- ผลลัพธ์: `SMAPI-Android-4.5.2.5-(<buildCode>).zip` ในโฟลเดอร์เดียวกัน
- เวอร์ชัน Android มาจาก `EarlyConstants.RawApiVersionForAndroid` ใน `src/SMAPI/Constants.Android.cs`
  (`RawApiVersion` + `AndroidPatchNumber`) — bump `AndroidPatchNumber` มือเมื่อออกรุ่นแก้บั๊ก Android

---

## Skill: Deploy + test บนเครื่อง (ลำดับมาตรฐาน)

Build กับ deploy แยกกัน — CLI build ต้องไม่พึ่งเครื่อง/adb

ใน Visual Studio: target `AndroidDeployAndPlay` (`Directory.Build.targets`) รัน `AfterTargets="Build"`
เฉพาะ project SMAPI + config Android Debug/Release — เรียก
`push-smapi.ps1 -StopApp -PlayGame` ให้เอง (push DLL → เปิด launcher → สั่ง `MCP_PlayGame`)
เช่นกด Shift+F6 แล้วเกมขึ้นเลย. ปิดด้วย `-p:AutoDeployToDevice=false`; CLI ไม่ auto deploy
เว้นสั่ง `-p:AutoDeployToDevice=true` (target ใช้ `IgnoreExitCode` — เครื่องไม่ต่อก็ไม่ทำให้ build fail)

ทุกครั้งที่ทดสอบให้ทำ 4 ขั้นนี้ตามลำดับ ห้ามข้าม:

1. **Stop App** — ปิด launcher ก่อน กัน DLL ค้างใน process
   ```
   mobile_terminate_app { packageName: "abc.smapi.gameloader" }
   # หรือ tool `Stop App`
   ```
2. **Push DLL** — คัดลอก DLL ที่ build แล้วลงเครื่อง
   ```powershell
   .\scripts\push-smapi.ps1                 # -Configuration, -Platform, -PackageName, -Adb
   .\scripts\push-smapi.ps1 -StopApp        # ให้ script force-stop เอง
   .\scripts\push-smapi.ps1 -StopApp -PlayGame  # push + เปิด launcher + สั่ง Play Game
   ```
   (ถ้าไม่ใช้ script: `adb push "src/SMAPI/bin/Arm64/Android Release/StardewModdingAPI.dll" "/storage/emulated/0/Android/data/abc.smapi.gameloader/files/Stardew Assemblies/StardewModdingAPI.dll"` — Git Bash ต้องมี `MSYS_NO_PATHCONV=1` และ quote path)
3. **Start App** — เปิด launcher
   ```
   Start App
   # หรือ mobile_launch_app { packageName: "abc.smapi.gameloader" }
   ```
4. **Adb MCP Play Game** — กด Play Game ผ่าน Adb Bridge
   ```
   Play Game
   # หรือ mobile_terminate/launch แล้ว broadcast ตาม § ถัดไป
   ```

### ต้อง push อะไรบ้าง

| เปลี่ยนอะไร | push |
|---|---|
| โค้ดใน `src/SMAPI/` | `StardewModdingAPI.dll` ไฟล์เดียว (`push-smapi.ps1`) |
| `src/SMAPI.Toolkit/` หรือ dependency ใหม่ | เพิ่ม `SMAPI.Toolkit.dll`, `SMAPI.Toolkit.CoreInterfaces.dll` หรือ DLL ที่เปลี่ยน |
| `SMAPI.config.json` / i18n / blacklist | push ลง `Stardew Assemblies/smapi-internal/` (config ต้องชื่อ `config.json`; i18n อยู่ `smapi-internal/i18n/`) |
| ไม่แน่ใจ / ทดสอบแบบ release | ใช้ zip จาก PackSMAPIZip แล้วติดตั้งผ่าน launcher (หรือแตก zip ลง `Stardew Assemblies/` โดยตัด root folder ออก) |

รายการ DLL ทั้งหมดอยู่ที่ `src/PackSMAPIZip/dependencies.txt`
DLL ที่ launcher โหลดจริง: `/storage/emulated/0/Android/data/abc.smapi.gameloader/files/Stardew Assemblies/StardewModdingAPI.dll`

---

## Skill: รันแอป + ทดสอบเกม (mobile-mcp + Adb Bridge)

### 1) เตรียม device

```
mobile_list_available_devices
mobile_get_screen_size      # ต้องส่ง device ทุก call
```

เครื่องทดสอบปัจจุบัน: POCO F3 (Android 13, arm64) — id ตัวอย่าง `2cd8cc45`

### 2) ตรวจว่า launcher พร้อม

หลัง Start App ให้เช็ก foreground ก่อนยิง Play Game:

```
mobile_get_foreground_app   # ต้องเป็น abc.smapi.gameloader / ...LauncherActivity
```

### 3) Click Play Game ผ่าน Adb Bridge

Adb Bridge คือ `McpDebugReceiver` ใน launcher (`Dev`/`DEBUG` build เท่านั้น)
เรียก tool Adb MCP **Play Game**; ถ้า host ไม่มี MCP `adb-bridge` ให้ใช้ broadcast ที่ documented ใน
`../SMAPI-Android-Launcher/Launcher/docs/adb-command-bridge.md`:

```bash
MSYS_NO_PATHCONV=1 adb shell am broadcast -a app.mcp.CMD --es cmd MCP_PlayGame
# สำเร็จ: data="starting_game"
```

ข้อกำหนดของ bridge:
- launcher activity ต้องยัง alive และอยู่ foreground
- ถ้าได้ `data=""` = ไม่มี receiver (แอปไม่ได้รัน หรือเป็น Release build)
- ถ้าได้ `error:unknown_cmd` = สะกด `cmd` ผิด (case-sensitive)

Fallback ถ้าใช้ bridge ไม่ได้: `mobile_take_screenshot` → `mobile_list_elements_on_screen`
→ `mobile_click_on_screen_at_coordinates` ที่ปุ่ม **Play Game**

### 4) ยืนยันว่าเกมขึ้น

```
mobile_get_foreground_app          # ควรเป็น abc.smapi.gameloader (SMAPIActivity)
mobile_take_screenshot
mobile_get_device_logs { filter: ["process=abc.smapi.gameloader"] }
```

Play Game จะ return `starting_game` ทันที แต่เกมโหลดต่อใน background — รอแล้วตรวจซ้ำ

### 5) อ่าน log

- SMAPI log บนเครื่อง:
  `/storage/emulated/0/Android/data/abc.smapi.gameloader/files/ErrorLogs/SMAPI-latest.txt`
  ```bash
  adb shell 'cat "/storage/emulated/0/Android/data/abc.smapi.gameloader/files/ErrorLogs/SMAPI-latest.txt"' 
  # หรือ pull ออกมา
  MSYS_NO_PATHCONV=1 adb pull "/storage/emulated/0/Android/data/abc.smapi.gameloader/files/ErrorLogs/SMAPI-latest.txt" .
  ```
- logcat ที่ต้องการ tag/format เฉพาะ: `adb logcat -s SMAPI-Tag`
- ผ่าน mobile-mcp: `mobile_get_device_logs` (filter `process=abc.smapi.gameloader`,
  `tag=AndroidRuntime`, `level=Error`) — เก็บเยอะใช้ `saveTo`

### 6) ทดสอบ UI launcher (ถ้าเกี่ยวกับหน้า launcher)

ทำตาม `../SMAPI-Android-Launcher/Launcher/AGENTS.md` §5: ใช้ `ref` จาก
`mobile_list_elements_on_screen` ไม่เดาพิกัด, screenshot ยืนยันทุก action

### 7) ทดสอบเสียง OGG (`play_ogg` / `stop_ogg` + ADB bridge)

คำสั่งสำหรับตรวจ vorbis streaming ผ่าน `OggStreamSoundEffect` (เล่น `.ogg` ตรง ๆ):

```
play_ogg "<path หรือ cue id>" [loop]   # เช่น play_ogg FallInRidgeside
play_ogg list                          # ดู cue .ogg ที่โหลดจาก Data/AudioChanges
stop_ogg                               # หยุดเสียงที่ play_ogg เล่นล่าสุด
```

`play_ogg` รับได้ทั้ง absolute path หรือ Id ของ cue ที่มอดลงทะเบียน (เช่น Ridgeside/SVE)
และจะหยุดเพลง title ก่อนเพื่อให้ได้ยินชัด — คลาสกลางอยู่ที่
`src/SMAPI/Mobile/Audio/OggPlaybackSession.cs`

**ADB bridge** — ส่งคำสั่ง SMAPI เข้าเกมที่รันอยู่จาก shell โดยไม่ต้องพิมพ์ในเกม:

```bash
./scripts/smapi-adb.sh "play_ogg FallInRidgeside"
./scripts/smapi-adb.sh stop_ogg
./scripts/smapi-adb.sh clear
```

หรือ PowerShell: `.\scripts\smapi-adb.ps1 "play_ogg FallInRidgeside"`

กลไก: `SmapiAdbBridge` poll ไฟล์ `.../files/adb-commands.txt` ทุก ~100ms แล้วส่งแต่ละบรรทัด
เข้า console queue (ใช้ได้กับทุกคำสั่ง SMAPI ไม่ใช่แค่เสียง) — ใช้ไฟล์แทน `BroadcastReceiver`
เพราะ SMAPI เป็น DLL ที่โหลดตอน runtime จึงไม่มี Java peer ของ receiver ใน APK
คำสั่งที่มี `SMAPIAdb command ` นำหน้าจะถูกตัด prefix ให้อัตโนมัติ

---

## Path บนเครื่อง (package `abc.smapi.gameloader`)

| ข้อมูล | Path |
|---|---|
| Game + SMAPI assemblies | `.../files/Stardew Assemblies/` |
| Mods | `.../files/Mods/` |
| Saves | `.../files/Saves/` |
| SMAPI logs | `.../files/ErrorLogs/SMAPI-latest.txt` |
| แกน `...` | `/storage/emulated/0/Android/data/abc.smapi.gameloader/files` |

Log ชื่อ `SMAPI-latest.txt`; ถ้ามีหลาย instance จะเป็น `SMAPI-latest.player-2.txt` ฯลฯ

---

## Skill: Merge upstream รุ่นใหม่

ทำแบบนี้เท่านั้น ห้าม copy patch ไปแปะมือ:

```bash
git status                  # ต้อง clean
git tag backup-pre-<version>
git fetch upstream --tags
git switch -c sync/<version>
git merge <version>         # เช่น 4.5.2
```

### Conflict policy (ไฟล์ที่เจอบ่อย)

| ไฟล์ | เอาแบบไหน |
|---|---|
| `Constants.cs` | upstream + ของ Android อยู่ใน `Constants.Android.cs` |
| `Monitor.cs` / `LogManager.cs` | logic upstream + คง lock/log hook ของ Android |
| `SCore.cs` | คง block `AndroidModLoaderManager`/`Task.Run` + รับฟีเจอร์ upstream (loose-file scan, `ReloadSettings`, GMCM) |
| `ModContentManager.cs` | upstream + `OpenStream` override อยู่ใน `ModContentManager.Android.cs` |
| `ColorfulConsoleWriter.cs`, `build/deploy-local-smapi.targets` | upstream (ของ Android ไม่จำเป็น) |
| `ColorSchemeConfig.cs` | upstream ลบทิ้ง → ลบตาม |
| Project ที่ fork ลบไว้ (Installer/ConsoleCommands/Tests/Web/SaveBackup) | `git rm` |
| `SMAPI.sln` | ห้ามเอากลับมา — fork ใช้ `src/SMAPI-Android.slnx` เป็น solution หลัก |
| `SMAPI.slnx` (upstream) | ปล่อยไฟล์ไว้ ไม่ต้องใช้ (fork ใช้ `SMAPI-Android.slnx`) |

### หลัง merge

1. `grep -rn "<<<<<<<\|>>>>>>>" src` ต้องว่าง
2. ตรวจ `field` keyword (C#14) — fork ใช้ SDK 9 จึงเขียน backing field แทน
   (`ModFolder.Directory`, `AssetInfo.NameWithoutLocale`, `Monitor.IsVerbose`)
3. Compile:
   ```powershell
   dotnet build src/SMAPI/SMAPI.csproj -t:Compile -c "Android Release" -p:Platform=ARM64 -p:GamePath="$PWD\src\ReferenceAssemblies\Game"
   ```
4. Dry-run merge ซ้ำ ต้องไม่มี conflict:
   ```bash
   git merge-tree --write-tree --name-only HEAD <version>
   ```
5. ทดสอบบนเครื่องจริงก่อนรายงานว่าเสร็จ

---

## Verification checklist

ก่อนบอกว่างานเสร็จ:

- [ ] compile 0 errors ด้วย config `Android Release` + `SMAPI_FOR_ANDROID`
- [ ] ถ้าแตะ `src/SMAPI/`: push DLL ไป `Stardew Assemblies/` แล้ว launch ใหม่
- [ ] Play Game ขึ้น (`MCP_PlayGame` คืน `starting_game` + foreground เป็น SMAPIActivity)
- [ ] `ErrorLogs/SMAPI-latest.txt` ไม่มี exception ใหม่ที่เกิดจาก SMAPI
- [ ] mod ยังโหลด (log มี `Loaded N mods`) และถ้าเกี่ยว GMCM ต้องมี GMCM ≥ 1.9.6
- [ ] ถ้าเป็นงาน UI/launcher: มี screenshot ยืนยัน
- [ ] merge-friendly: การแก้อยู่ใน `*.Android.cs`/guard, comment `// Android:`, ไม่มี binary หลุด,
      `git merge-tree` กับ upstream tag ไม่สร้าง conflict ใหม่

## Known pitfalls

- **`GamePath` auto-detect ล้ม** → ใส่ `-p:GamePath="$PWD\src\ReferenceAssemblies\Game"`
- **build แล้วไม่มีอะไรลงเครื่อง** → ถูกต้อง: deploy ต้องเรียก `scripts/push-smapi.ps1` + Start App/Play Game เอง
- **`scripts/push-smapi.ps1` ฟ้อง no device** → ต่อ USB/เปิด adb ก่อน; ตรวจด้วย `adb devices`
- **build เต็มแล้วไฟล์ถูก lock** → ปิด Visual Studio ก่อน หรือใช้ `-t:Compile`
- **path มีช่องว่าง** (`Stardew Assemblies`) → quote และใช้ `MSYS_NO_PATHCONV=1` ใน Git Bash
- **แก้ DLL แล้วพฤติกรรมไม่เปลี่ยน** → ยังไม่ force-stop/launch ใหม่
- **`TypeLoadException: Could not resolve type ... (SMAPI.Toolkit)`** → push แค่ `StardewModdingAPI.dll`
  แต่ `SMAPI.Toolkit.dll`/dependency ยังเป็นเวอร์ชันเก่า; push DLL ทุกตัวใน `dependencies.txt` +
  `smapi-internal/` ตามตารางด้านบน
- **`PlatformNotSupportedException: Console.get_BackgroundColor()`** → Android ไม่มี console;
  `ColorfulConsoleWriter` บังคับ `MonitorColorScheme.None` บน Android แล้ว ถ้ากลับมาให้ตรวจจุดนี้
- **`data=""` จาก Adb Bridge** → แอปไม่ได้รัน หรือใช้ Release build (bridge มีเฉพาะ Dev/DEBUG)
- **`field` keyword** → หลีกเลี่ยง เพราะ SDK 9.0.312 ใน `global.json` ไม่รองรับ C#14
- **แอปสตาร์ทช้า** → ถ้าเพิ่ม loose-file scan/ของหนักตอน startup ให้ย้ายเข้า background task ไม่บล็อก main thread

## References

- `../SMAPI-Android-Launcher/AGENTS.md` — กฎ launcher
- `../SMAPI-Android-Launcher/Launcher/AGENTS.md` — build/install/ตรวจ UI launcher
- `../SMAPI-Android-Launcher/Launcher/docs/adb-command-bridge.md` — Adb Bridge commands ทั้งหมด
- `../SMAPI-Android-Launcher/Launcher/docs/building.md` — build prerequisites, assembly store
- `docs/android-mobile-audit.md` — backlog/audit ของ `src/SMAPI/Mobile/*` (P0/P1/P2 + test plan)
- `docs/android-audio-cue-loading.md` — ทำไม audio cue startup เคยช้า + วิธี optimize (decode off main thread)
- `docs/release-notes.md` — upstream changes; `docs/technical/smapi.md` — build/technical docs
