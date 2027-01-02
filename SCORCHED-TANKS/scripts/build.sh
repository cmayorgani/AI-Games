#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
TARGET="${1:-all}"
cd -- "$GAME_DIR"

if [[ "$TARGET" == "test" || "$TARGET" == "build" || "$TARGET" == "linux" || "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    dotnet test ScorchedTanks.sln -c Release
fi
if [[ "$TARGET" == "test" ]]; then exit 0; fi

if [[ "$TARGET" == "build" || "$TARGET" == "linux" || "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    dotnet build ScorchedTanks.sln -c Release
    dotnet build ScorchedTanks.csproj -c Release
fi
if [[ "$TARGET" == "build" ]]; then exit 0; fi

GODOT="${GODOT_BIN:-$HOME/.local/bin/godot-mono}"
"$GODOT" --headless --path "$GAME_DIR" --import

if [[ "$TARGET" == "linux" || "$TARGET" == "all" ]]; then
    mkdir -p "$GAME_DIR/build/linux"
    "$GODOT" --headless --path "$GAME_DIR" --export-release "Linux" "$GAME_DIR/build/linux/ScorchedTanks-Linux.x86_64"
fi
if [[ "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    mkdir -p "$GAME_DIR/build/windows"
    "$GODOT" --headless --path "$GAME_DIR" --export-release "Windows" "$GAME_DIR/build/windows/ScorchedTanks-Windows.exe"
fi
if [[ "$TARGET" == "installers" || "$TARGET" == "all" ]]; then
    [[ -f "$GAME_DIR/build/linux/ScorchedTanks-Linux.x86_64" ]] && "$GAME_DIR/packaging/build-linux-deb.sh"
    [[ -f "$GAME_DIR/build/windows/ScorchedTanks-Windows.exe" ]] && "$GAME_DIR/packaging/build-windows-package.sh"
fi
printf 'Build (%s) completado en %s/build.\n' "$TARGET" "$GAME_DIR"
