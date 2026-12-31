# Carpeta de Builds e Instaladores de Pong v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`Pong-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x64 (`Pong-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `pong_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/pong`, `/usr/bin/pong`, icono y entrada de menú).
  - `Pong-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-Pong.bat` / `Desinstalar-Pong.bat`.
  - Script Inno Setup 6 opcional en `../packaging/windows/pong-setup.iss` (`AppId={{A2049F10-6C8E-4A7B-8D2F-100000000012}}`).

## Comandos

```bash
./scripts/build.sh test        # pruebas xUnit en Release
./scripts/build.sh build       # compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```
