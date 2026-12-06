# Send an SMAPI console command to the running game through the in-game ADB bridge.
#
# The bridge watches this file on the game's main thread and runs each new line as a
# normal SMAPI console command:
#   /storage/emulated/0/Android/data/<pkg>/files/adb-commands.txt
#
# Usage:
#   .\scripts\smapi-adb.ps1 "play_ogg FallInRidgeside"
#   .\scripts\smapi-adb.ps1 stop_ogg
#   .\scripts\smapi-adb.ps1 clear
param(
    [Parameter(Mandatory = $true, ValueFromRemainingArguments = $true)]
    [string[]] $Command,

    [string] $PackageName = "abc.smapi.gameloader",

    [string] $Adb = "adb"
)

$ErrorActionPreference = "Stop"

$queuePath = "/storage/emulated/0/Android/data/$PackageName/files/adb-commands.txt"

if ($Command.Count -eq 1 -and $Command[0] -eq "clear") {
    & $Adb shell ": > '$queuePath'"
    Write-Host "Cleared $queuePath"
    return
}

$text = $Command -join " "
$remote = "printf '%s\n' '$text' >> '$queuePath'"

& $Adb shell $remote
Write-Host "Queued: $text"
