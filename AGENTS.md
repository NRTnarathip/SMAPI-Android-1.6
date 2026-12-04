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
- อย่าแตะ `src/DependenciesDll/`, `build/0Harmony.dll`, `SharedLibs` ของ launcher — เป็น binary ที่ pin ไว้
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
| Game DLL อ้างอิง | `src/DependenciesDll/` |
| Android-only code | `src/SMAPI/Mobile/` +ไฟล์ `*.Android.cs` |
| Packer (สร้าง zip) | `src/PackSMAPIZip/` |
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
   `src/DependenciesDll/smapi-internal/` (build ด้วย `-p:CopyToGameFolder=false`)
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
  -p:GamePath="$PWD\src\DependenciesDll" -p:CopyToGameFolder=false --nologo
```

- เกณฑ์ผ่าน: `0 Error(s)`
- `-t:Compile` ไม่รัน post-build (ไม่ต้องมี adb/เครื่องต่อ)
- `-p:CopyToGameFolder=false` กัน MSBuild copy DLL ที่เพิ่ง build ทับ `src/DependenciesDll/smapi-internal/`
- ถ้าใช้ Git Bash ให้เปลี่ยน `$PWD\src\DependenciesDll` เป็น `"$(pwd)/src/DependenciesDll"`

### Build เต็ม (ได้ DLL พร้อม push)

```powershell
dotnet build src/SMAPI/SMAPI.csproj `
  -c "Android Release" -p:Platform=ARM64 `
  -p:GamePath="$PWD\src\DependenciesDll" -p:CopyToGameFolder=false --nologo
```

- ถ้า auto-detect game path ล้ม ให้ส่ง `-p:GamePath=...` ตามด้านบนเสมอ
- `-p:CopyToGameFolder=false` จำเป็น: ถ้าไม่ใส่ `deploy-local-smapi.targets` จะ copy
  `SMAPI.Toolkit*.dll` ที่เพิ่ง build ทับไฟล์ใน `src/DependenciesDll/smapi-internal/` (ทำให้ git dirty)
- Output: `src/SMAPI/bin/Arm64/Android Release/StardewModdingAPI.dll`
- Post-build (`src/SMAPI/post-build.cmd`) จะ force-stop launcher, push DLL และ start launcher
  ด้วย `--ez IsClickStartGame true` — ถ้าไม่มีเครื่องต่อจะ error ที่ step นี้ **ไม่ใช่ compile error**
  (ใช้ `-t:Compile` เมื่อไม่ต้องการ deploy)

### Pack zip สำหรับแจก/ติดตั้งผ่าน launcher

```powershell
cd src/PackSMAPIZip/bin/Release/net8.0
.\PackSMAPIZip.exe
```

- โปรแกรมใช้ `Directory.GetCurrentDirectory()` ไล่ขึ้น 4 ระดับไปหา `src/SMAPI/bin/Arm64/Android Release`
  **ต้องรันจากโฟลเดอร์ output ของ PackSMAPIZip** (หรือใช้ shortcut `PackSMAPIZip BinOutput.lnk`)
- ผลลัพธ์: `SMAPI-Android-4.5.2.5-(<buildCode>).zip` ในโฟลเดอร์เดียวกัน
- เวอร์ชัน Android มาจาก `EarlyConstants.RawApiVersionForAndroid` ใน `src/SMAPI/Constants.Android.cs`
  (`"4.5.2." + AndroidFixBugVersionCode`) — bump มือเมื่ออัปเวอร์ชัน

---

## Skill: อัปโหลด SMAPI ไปทดสอบบนเครื่อง

DLL ที่ launcher โหลดจริงคือไฟล์เดียวใน:

```
/storage/emulated/0/Android/data/abc.smapi.gameloader/files/Stardew Assemblies/StardewModdingAPI.dll
```

คำสั่ง (Git Bash — ใส่ `MSYS_NO_PATHCONV=1` และ quote path ที่มีช่องว่าง):

```bash
# 1) หยุดแอปก่อน กันไฟล์ถูกล็อก
adb shell am force-stop abc.smapi.gameloader

# 2) push DLL ที่เพิ่ง build
MSYS_NO_PATHCONV=1 adb push \
  "src/SMAPI/bin/Arm64/Android Release/StardewModdingAPI.dll" \
  "/storage/emulated/0/Android/data/abc.smapi.gameloader/files/Stardew Assemblies/StardewModdingAPI.dll"
```

### ต้อง push อะไรบ้าง

| เปลี่ยนอะไร | push |
|---|---|
| โค้ดใน `src/SMAPI/` | `StardewModdingAPI.dll` ไฟล์เดียวพอ |
| `src/SMAPI.Toolkit/` หรือ dependency ใหม่ | เพิ่ม `SMAPI.Toolkit.dll`, `SMAPI.Toolkit.CoreInterfaces.dll` หรือ DLL ที่เปลี่ยน |
| `SMAPI.config.json` / i18n / blacklist | push ลง `Stardew Assemblies/smapi-internal/` (config ต้องชื่อ `config.json`; i18n อยู่ `smapi-internal/i18n/`) |
| ไม่แน่ใจ / ทดสอบแบบ release | ใช้ zip จาก PackSMAPIZip แล้วติดตั้งผ่าน launcher (หรือแตก zip ลง `Stardew Assemblies/` โดยตัด root folder ออก) |

รายการ DLL ทั้งหมดอยู่ที่ `src/PackSMAPIZip/dependencies.txt`

หลัง push แล้ว **ต้อง launch แอปใหม่** (ดู Skill ถัดไป) อย่าลืมว่า DLL เก่าจะยังอยู่ใน process
ถ้าไม่ force-stop ก่อน

---

## Skill: รันแอป + ทดสอบเกม (mobile-mcp + Adb Bridge)

### 1) เตรียม device

```
mobile_list_available_devices
mobile_get_screen_size      # ต้องส่ง device ทุก call
```

เครื่องทดสอบปัจจุบัน: POCO F3 (Android 13, arm64) — id ตัวอย่าง `2cd8cc45`

### 2) รัน launcher

**เมื่อจะทดสอบ SMAPI ให้เรียก tool `Start App` ก่อน แล้วเรียก Adb MCP `Play Game` ทันที**
(อย่าเสียเวลาไล่ tap UI ถ้า tool มีให้ใช้):

```
Start App                  # tool ของ host/MCP ที่เปิดแอป abc.smapi.gameloader
Adb MCP: Play Game        # Click Play Game ผ่าน Adb Bridge
```

ถ้า host ไม่มี tool ชื่อนี้ ให้ใช้ mobile-mcp แทน:

```
mobile_terminate_app { packageName: "abc.smapi.gameloader" }
mobile_launch_app    { packageName: "abc.smapi.gameloader" }
mobile_get_foreground_app
```

ยืนยัน foreground เป็น `abc.smapi.gameloader` (activity `...LauncherActivity`)

### 3) Click Play Game ผ่าน Adb Bridge

Adb Bridge คือ `McpDebugReceiver` ใน launcher (`Dev`/`DEBUG` build เท่านั้น)
**ลำดับที่ต้องใช้: เรียก tool `Start App` → เรียก Adb MCP `Play Game` (Click Play Game)**
ถ้า host มี MCP server `adb-bridge` พร้อม tool **Play Game** ให้เรียก tool นั้นเลย

ถ้าไม่มี MCP นั้น ให้ใช้ broadcast ที่ documented ใน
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
| `SMAPI.sln` | เก็บของ fork (upstream เปลี่ยนเป็น `.slnx`; ปล่อย `.slnx` ไว้ ไม่ต้องใช้) |

### หลัง merge

1. `grep -rn "<<<<<<<\|>>>>>>>" src` ต้องว่าง
2. ตรวจ `field` keyword (C#14) — fork ใช้ SDK 9 จึงเขียน backing field แทน
   (`ModFolder.Directory`, `AssetInfo.NameWithoutLocale`, `Monitor.IsVerbose`)
3. Compile:
   ```powershell
   dotnet build src/SMAPI/SMAPI.csproj -t:Compile -c "Android Release" -p:Platform=ARM64 -p:GamePath="$PWD\src\DependenciesDll"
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

- **`GamePath` auto-detect ล้ม** → ใส่ `-p:GamePath="$PWD\src\DependenciesDll"`
- **post-build error `Activity class ... does not exist`** → launcher ยังไม่ติดตั้ง/ไม่มีเครื่อง; ไม่ใช่ compile error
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
- `docs/release-notes.md` — upstream changes; `docs/technical/smapi.md` — build/technical docs
