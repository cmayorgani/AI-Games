# Carpeta de Builds e Instaladores de Eagle Lander v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`EagleLander-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`EagleLander-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `eagle-lander_1.0.0_amd64.deb` — instalador nativo Debian / Ubuntu / Linux Mint (instala en `/opt/ai-games/eagle-lander`, crea `/usr/bin/eagle-lander`, entrada de menú e icono SVG).
  - `EagleLander-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-EagleLander.bat` / `Desinstalar-EagleLander.bat` (instala en `%LOCALAPPDATA%\AI-Games\EagleLander`).
  - Para asistente Inno Setup 6 en Windows, ver `../packaging/windows/eagle-lander-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Para usar un binario específico de Godot 4.5 .NET (mono), define `GODOT_BIN=/ruta/a/godot-mono`.
