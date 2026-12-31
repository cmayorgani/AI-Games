# Carpeta de Builds e Instaladores de Centipede v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`Centipede-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`Centipede-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `centipede_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/centipede`, `/usr/bin/centipede`, entrada de menú e icono).
  - `Centipede-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-Centipede.bat` y `Desinstalar-Centipede.bat` (`%LOCALAPPDATA%\AI-Games\Centipede`).
  - Para generar un instalador único `.exe` con Inno Setup 6 en Windows, usa `../packaging/windows/centipede-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Si quieres usar un binario específico de Godot 4.5 .NET (mono), pasa `GODOT_BIN=/ruta/a/godot-mono`.
