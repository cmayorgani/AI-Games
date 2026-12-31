#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
SRC_DIR="$GAME_DIR/build/windows"
EXE_FILE="$SRC_DIR/Paratrooper-Windows.exe"
OUT_DIR="$GAME_DIR/build/installers"
OUT_ZIP="$OUT_DIR/Paratrooper-Windows-${VERSION}-x64.zip"

if [[ ! -f "$EXE_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh windows\n' "$EXE_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

PKG_ROOT="$STAGE_DIR/Paratrooper-Windows-${VERSION}-x64"
mkdir -p "$PKG_ROOT/app" "$OUT_DIR"

cp -a "$SRC_DIR/." "$PKG_ROOT/app/"
cp "$GAME_DIR/packaging/windows/install-windows.ps1" "$PKG_ROOT/"
cp "$GAME_DIR/packaging/windows/Instalar-Paratrooper.bat" "$PKG_ROOT/"
cp "$GAME_DIR/packaging/windows/Desinstalar-Paratrooper.bat" "$PKG_ROOT/"
cp "$GAME_DIR/LICENSE" "$PKG_ROOT/LICENSE.txt"

cat > "$PKG_ROOT/LEEME.txt" << 'EOF'
Paratrooper — Defensa Antiaérea v1.0.0 (Windows 11 x64)
Autor: Carlos Mayorga Hernández (@cmayorgani)
Repositorio: https://github.com/cmayorgani/AI-Games
Licencia: GNU GPLv3 (GPL-3.0)

INSTALACION:
1. Extrae esta carpeta.
2. Ejecuta "Instalar-Paratrooper.bat" (no requiere administrador).
3. Abre "Paratrooper — Defensa Antiaérea" desde el Menu Inicio o Escritorio.

DESINSTALACION:
Usa "Aplicaciones instaladas" en Windows 11 o ejecuta "Desinstalar-Paratrooper.bat".
EOF

rm -f "$OUT_ZIP"
(cd "$STAGE_DIR" && zip -q -r "$OUT_ZIP" "Paratrooper-Windows-${VERSION}-x64")
printf 'Paquete instalador Windows generado: %s\n' "$OUT_ZIP"
