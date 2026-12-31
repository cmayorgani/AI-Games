# Carpeta de Builds e Instaladores de Pinball v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`Pinball-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x64 (`Pinball-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `pinball_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/pinball`, `/usr/bin/pinball`, icono y entrada de menú).
  - `Pinball-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-Pinball.bat` / `Desinstalar-Pinball.bat`.
  - Script Inno Setup 6 opcional en `../packaging/windows/pinball-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```
