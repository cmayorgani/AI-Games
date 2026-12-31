# Carpeta de Builds e Instaladores — ASTEROIDES v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios están excluidos de Git mediante `.gitignore` y se distribuyen vía **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`Asteroides-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`Asteroides-Windows.exe`).
- `build/installers/`:
  - `asteroides_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/asteroides`, `/usr/bin/asteroides`, menú e icono SVG).
  - `Asteroides-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-Asteroides.bat` / `Desinstalar-Asteroides.bat`.
  - Para instalador único `.exe` en Windows con Inno Setup 6, utiliza `../packaging/windows/asteroides-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```
