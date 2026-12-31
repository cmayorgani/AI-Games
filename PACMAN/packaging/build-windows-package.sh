#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PACMAN_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
SRC_DIR="$PACMAN_DIR/build/windows"
EXE_FILE="$SRC_DIR/PacMan-Windows.exe"
OUT_DIR="$PACMAN_DIR/build/installers"
OUT_ZIP="$OUT_DIR/PacMan-Windows-${VERSION}-x64.zip"

if [[ ! -f "$EXE_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh windows\n' "$EXE_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

PKG_ROOT="$STAGE_DIR/PacMan-Windows-${VERSION}-x64"
mkdir -p "$PKG_ROOT/app" "$OUT_DIR"

cp -a "$SRC_DIR/." "$PKG_ROOT/app/"
cp "$PACMAN_DIR/packaging/windows/install-windows.ps1" "$PKG_ROOT/"
cp "$PACMAN_DIR/packaging/windows/Instalar-PacMan.bat" "$PKG_ROOT/"
cp "$PACMAN_DIR/packaging/windows/Desinstalar-PacMan.bat" "$PKG_ROOT/"
cp "$PACMAN_DIR/../LICENSE" "$PKG_ROOT/LICENSE.txt"

cat > "$PKG_ROOT/LEEME.txt" << 'EOF'
Pac-Man — Laberinto Arcade v1.0.0 (Windows 11 x64)
Autor: Carlos Mayorga Hernández (@cmayorgani)
Repositorio: https://github.com/cmayorgani/AI-Games

INSTALACION:
1. Extrae esta carpeta.
2. Ejecuta "Instalar-PacMan.bat" (no requiere administrador).
3. Abre "Pac-Man — Laberinto Arcade" desde el Menu Inicio o Escritorio.

DESINSTALACION:
Usa "Aplicaciones instaladas" en Windows 11 o ejecuta "Desinstalar-PacMan.bat".
EOF

rm -f "$OUT_ZIP"
(cd "$STAGE_DIR" && zip -q -r "$OUT_ZIP" "PacMan-Windows-${VERSION}-x64")
printf 'Paquete instalador Windows generado: %s\n' "$OUT_ZIP"
