#!/usr/bin/env bash
# Send an SMAPI console command to the running game through the in-game ADB bridge.
#
# The bridge watches this file on the game's main thread and runs each new line as a
# normal SMAPI console command:
#   /storage/emulated/0/Android/data/<pkg>/files/adb-commands.txt
#
# Usage:
#   ./scripts/smapi-adb.sh "play_ogg FallInRidgeside"
#   ./scripts/smapi-adb.sh stop_ogg
#   ./scripts/smapi-adb.sh clear
set -euo pipefail

PKG="${SMAPI_PACKAGE:-abc.smapi.gameloader}"
ADB="${ADB:-adb}"
QUEUE_PATH="/storage/emulated/0/Android/data/$PKG/files/adb-commands.txt"

if [ "$#" -eq 0 ]; then
    echo "Usage: $0 \"<SMAPI console command>\" | clear" >&2
    exit 2
fi

if [ "$1" = "clear" ]; then
    MSYS_NO_PATHCONV=1 "$ADB" shell ": > '$QUEUE_PATH'"
    echo "Cleared $QUEUE_PATH"
    exit 0
fi

COMMAND="$*"

MSYS_NO_PATHCONV=1 "$ADB" shell "printf '%s\n' '$COMMAND' >> '$QUEUE_PATH'"
echo "Queued: $COMMAND"
