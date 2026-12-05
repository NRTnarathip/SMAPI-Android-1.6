<#
.SYNOPSIS
    Push the built SMAPI Android DLL to the launcher's app-external files.

.DESCRIPTION
    Copies `StardewModdingAPI.dll` into
    `/storage/emulated/0/Android/data/<PackageName>/files/Stardew Assemblies/`.

    With -PlayGame it also restarts the launcher and triggers Play Game through the
    Adb Bridge. Visual Studio builds call this script automatically through the
    AndroidDeployAndPlay target; CLI builds don't (see AutoDeployToDevice).

.PARAMETER Configuration
    Build configuration that contains the DLL (default: "Android Release").

.PARAMETER Platform
    Build platform folder (default: ARM64).

.PARAMETER PackageName
    Launcher package name (default: abc.smapi.gameloader).

.PARAMETER Adb
    adb executable name or path (default: adb).

.PARAMETER DllPath
    Explicit path to StardewModdingAPI.dll. Defaults to the build output for
    -Configuration/-Platform.

.PARAMETER StopApp
    Force-stop the launcher before pushing.

.PARAMETER PlayGame
    After the push, start the launcher and trigger Play Game through the Adb Bridge.

.EXAMPLE
    .\scripts\push-smapi.ps1

.EXAMPLE
    .\scripts\push-smapi.ps1 -StopApp -PlayGame
#>
[CmdletBinding()]
param(
    [string] $Configuration = "Android Release",
    [string] $Platform = "ARM64",
    [string] $PackageName = "abc.smapi.gameloader",
    [string] $Adb = "adb",
    [string] $DllPath,
    [switch] $StopApp,
    [switch] $PlayGame
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$localDll = if ($DllPath) { $DllPath } else { Join-Path $repoRoot "src\SMAPI\bin\$Platform\$Configuration\StardewModdingAPI.dll" }
$remoteDll = "/storage/emulated/0/Android/data/$PackageName/files/Stardew Assemblies/StardewModdingAPI.dll"

if (-not (Test-Path -LiteralPath $localDll)) {
    throw "SMAPI DLL not found: $localDll. Build it first with -c `"$Configuration`" -p:Platform=$Platform."
}

$state = & $Adb get-state 2>$null
if ($LASTEXITCODE -ne 0 -or $state -notcontains "device") {
    throw "No adb device is connected (adb get-state failed)."
}

if ($StopApp) {
    & $Adb shell am force-stop $PackageName
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to stop $PackageName."
    }
}

& $Adb push $localDll $remoteDll
if ($LASTEXITCODE -ne 0) {
    throw "Failed to push $localDll to the device."
}

$size = (Get-Item -LiteralPath $localDll).Length
Write-Host "Pushed $localDll ($size bytes)"

if (-not $PlayGame) {
    Write-Host "Next: start the launcher and Play Game (Start App -> Adb MCP Play Game)."
    return
}

# start the launcher
& $Adb shell monkey -p $PackageName -c android.intent.category.LAUNCHER 1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw "Failed to start $PackageName."
}

# wait until the launcher is the resumed activity, otherwise the bridge receiver isn't registered
$ready = $false
$deadline = (Get-Date).AddSeconds(20)
$resumedPattern = "ResumedActivity.*$([regex]::Escape($PackageName))"
while ((Get-Date) -lt $deadline) {
    $resumed = & $Adb shell dumpsys activity activities 2>$null | Select-String -Pattern $resumedPattern
    if ($resumed) {
        $ready = $true
        break
    }
    Start-Sleep -Milliseconds 500
}
if (-not $ready) {
    Write-Warning "Launcher did not reach the foreground within 20s; sending Play Game anyway."
}

# wait until the dynamic bridge receiver answers (it registers in LauncherActivity.OnCreate)
$bridgePattern = 'data="(home|mods|saves|log|settings|mod-config)"'
$deadline = (Get-Date).AddSeconds(20)
while ((Get-Date) -lt $deadline) {
    $state = & $Adb shell am broadcast -a app.mcp.CMD --es cmd MCP_GetState 2>&1 | Out-String
    if ($state -match $bridgePattern) {
        break
    }
    Start-Sleep -Milliseconds 500
}

# trigger Play Game through the Adb Bridge (Dev/DEBUG launcher builds only)
$result = & $Adb shell am broadcast -a app.mcp.CMD --es cmd MCP_PlayGame 2>&1 | Out-String
if ($result -match "starting_game") {
    Write-Host "Play Game triggered."
}
else {
    Write-Warning "Play Game broadcast did not return starting_game. Is the launcher a Dev/DEBUG build? Output: $($result.Trim())"
}
