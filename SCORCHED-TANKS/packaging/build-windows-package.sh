#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
OUT_DIR="$GAME_DIR/build/installers"
OUT_ZIP="$OUT_DIR/ScorchedTanks-Windows-${VERSION}-x64.zip"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT
PKG_ROOT="$STAGE_DIR/ScorchedTanks-Windows-${VERSION}-x64"
mkdir -p "$PKG_ROOT/app" "$OUT_DIR"
cp -a "$GAME_DIR/build/windows/." "$PKG_ROOT/app/"
cp "$GAME_DIR/LICENSE" "$PKG_ROOT/LICENSE.txt"
rm -f "$OUT_ZIP"
(cd "$STAGE_DIR" && zip -q -r "$OUT_ZIP" "ScorchedTanks-Windows-${VERSION}-x64")
printf 'Paquete Windows generado: %s\n' "$OUT_ZIP"
