#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
TARGET="${1:-all}"

case "$TARGET" in
    test|build|linux|windows|installers|all)
        ;;
    *)
        printf 'Uso: %s [test|build|linux|windows|installers|all]\n' "$0" >&2
        exit 2
        ;;
esac

cd -- "$GAME_DIR"

if [[ "$TARGET" == "test" || "$TARGET" == "build" || "$TARGET" == "linux" || "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    printf '==> Ejecutando pruebas unitarias (BrickBreaker.sln)...\n'
    dotnet test BrickBreaker.sln -c Release
fi

if [[ "$TARGET" == "test" ]]; then
    printf 'Pruebas completadas correctamente.\n'
    exit 0
fi

if [[ "$TARGET" == "build" || "$TARGET" == "linux" || "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    printf '==> Compilando solucion C# en Release (BrickBreaker.sln)...\n'
    dotnet build BrickBreaker.sln -c Release

    printf '==> Compilando proyecto Godot C# en Release (BrickBreaker.csproj)...\n'
    dotnet build BrickBreaker.csproj -c Release
fi

if [[ "$TARGET" == "build" ]]; then
    printf 'Build Release completado correctamente.\n'
    exit 0
fi

find_godot() {
    if [[ -n "${GODOT_BIN:-}" ]]; then
        if [[ -x "$GODOT_BIN" ]]; then
            printf '%s\n' "$GODOT_BIN"
            return 0
        fi
        printf 'Error: GODOT_BIN="%s" no existe o no es ejecutable.\n' "$GODOT_BIN" >&2
        return 1
    fi

    for candidate in \
        "$HOME/.local/bin/godot-mono" \
        "$HOME/.local/opt/godot-4.5-mono/Godot_v4.5-stable_mono_linux_x86_64/Godot_v4.5-stable_mono_linux.x86_64"; do
        if [[ -x "$candidate" ]]; then
            printf '%s\n' "$candidate"
            return 0
        fi
    done

    for candidate in godot-mono godot4 godot; do
        if command -v "$candidate" >/dev/null 2>&1; then
            command -v "$candidate"
            return 0
        fi
    done

    printf 'Error: no se encontro Godot 4.5 .NET (mono) en PATH ni en ~/.local.\n' >&2
    printf 'La exportacion C# requiere Godot 4.5 .NET y sus plantillas 4.5.stable.mono.\n' >&2
    printf 'Define la ruta manualmente con: GODOT_BIN=/ruta/al/binario-godot-mono %s %s\n' "$0" "$TARGET" >&2
    return 1
}

if [[ "$TARGET" == "linux" || "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
    GODOT="$(find_godot)"
    printf '==> Usando Godot: %s\n' "$GODOT"

    printf '==> Importando recursos del proyecto en Godot...\n'
    "$GODOT" --headless --path "$GAME_DIR" --import

    if [[ "$TARGET" == "linux" || "$TARGET" == "all" ]]; then
        mkdir -p "$GAME_DIR/build/linux"
        printf '==> Exportando build nativo Linux x86_64...\n'
        "$GODOT" --headless --path "$GAME_DIR" --export-release "Linux" "$GAME_DIR/build/linux/BrickBreaker-Linux.x86_64"
    fi

    if [[ "$TARGET" == "windows" || "$TARGET" == "all" ]]; then
        mkdir -p "$GAME_DIR/build/windows"
        printf '==> Exportando build nativo Windows 11 x86_64...\n'
        "$GODOT" --headless --path "$GAME_DIR" --export-release "Windows" "$GAME_DIR/build/windows/BrickBreaker-Windows.exe"
    fi
fi

if [[ "$TARGET" == "installers" || "$TARGET" == "all" ]]; then
    if [[ -f "$GAME_DIR/build/linux/BrickBreaker-Linux.x86_64" ]]; then
        printf '==> Construyendo instalador nativo Linux (.deb)...\n'
        "$GAME_DIR/packaging/build-linux-deb.sh"
    fi

    if [[ -f "$GAME_DIR/build/windows/BrickBreaker-Windows.exe" ]]; then
        printf '==> Construyendo paquete instalador nativo Windows 11 (.zip)...\n'
        "$GAME_DIR/packaging/build-windows-package.sh"
    fi
fi

printf 'Build (%s) completado en %s/build.\n' "$TARGET" "$GAME_DIR"
