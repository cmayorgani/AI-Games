# Carpeta de Builds e Instaladores — Pac-Man v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`PacMan-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`PacMan-Windows.exe`).
- `build/installers/`:
  - `pacman_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint.
  - `PacMan-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-PacMan.bat` / `Desinstalar-PacMan.bat`.
  - Script Inno Setup 6 disponible en `../packaging/windows/pacman-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows
./scripts/build.sh all         # todo en un paso
```
