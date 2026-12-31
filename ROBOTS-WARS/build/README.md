# Carpeta de Builds e Instaladores de ROBOTS-WARS v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`RobotsWars-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`RobotsWars-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `robots-wars_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (instala en `/opt/ai-games/robots-wars`, crea `/usr/bin/robots-wars`, entrada de menú e icono SVG).
  - `RobotsWars-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-RobotsWars.bat` / `Desinstalar-RobotsWars.bat` (instala en `%LOCALAPPDATA%\AI-Games\ROBOTS-WARS`, accesos directos y registro de desinstalación).
  - Para instalador único `.exe` con asistente Inno Setup 6, usa `../packaging/windows/robots-wars-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Si deseas indicar un binario específico de Godot 4.5 .NET (mono), usa `GODOT_BIN=/ruta/a/godot-mono`.
