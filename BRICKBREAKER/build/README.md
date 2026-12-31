# Carpeta de Builds e Instaladores de BrickBreaker v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`BrickBreaker-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`BrickBreaker-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `brickbreaker_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/brickbreaker`, `/usr/bin/brickbreaker`, entrada de menú e icono).
  - `BrickBreaker-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-BrickBreaker.bat` y `Desinstalar-BrickBreaker.bat` (`%LOCALAPPDATA%\AI-Games\BrickBreaker`).
  - Para generar un instalador único `.exe` con Inno Setup 6 en Windows, usa `../packaging/windows/brickbreaker-setup.iss`.

## Comandos

```bash
./scripts/build.sh test        # pruebas xUnit (Release)
./scripts/build.sh build       # compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Si quieres usar un binario específico de Godot 4.5 .NET (mono), pasa `GODOT_BIN=/ruta/a/godot-mono`.
