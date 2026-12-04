<#
.SYNOPSIS
    Push the built SMAPI Android DLL to the launcher's app-external files.

.DESCRIPTION
    Copies `StardewModdingAPI.dll` into
    `/storage/emulated/0/Android/data/<PackageName>/files/Stardew Assemblies/`.

    Deployment is intentionally separate from the build: the build must not require
    a connected device. Use mobile-mcp or the launcher UI to stop the app before
    pushing and to start the game afterwards.

.PARAMETER Configuration
    Build configuration that contains the DLL (default: "Android Release").

.PARAMETER Platform
    Build platform folder (default: ARM64).

.PARAMETER PackageName
    Launcher package name (default: abc.smapi.gameloader).

.PARAMETER Adb
    adb executable name or path (default: adb).

.PARAMETER StopApp
    Force-stop the launcher before pushing.

.EXAMPLE
    .\scripts\push-smapi.ps1

.EXAMPLE
    .\scripts\push-smapi.ps1 -StopApp
#>
[CmdletBinding()]
param(
    [string] $Configuration = "Android Release",
    [string] $Platform = "ARM64",
    [string] $PackageName = "abc.smapi.gameloader",
    [string] $Adb = "adb",
    [switch] $StopApp
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$localDll = Join-Path $repoRoot "src\SMAPI\bin\$Platform\$Configuration\StardewModdingAPI.dll"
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
Write-Host "Next: start the launcher and Play Game (Start App -> Adb MCP Play Game)."
