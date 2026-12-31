# Carpeta de Builds e Instaladores de ATC v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` (GitHub advierte a los 50 MB y bloquea a los 100 MB) y se distribuyen como adjuntos en **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`ATC-Linux.x86_64` + `data_ATC_linuxbsd_x86_64/`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`ATC-Windows.exe` + `data_ATC_windows_x86_64/`).
- `build/installers/` — instaladores listos para distribuir:
  - `atc_1.0.0_amd64.deb` — instalador nativo Debian / Ubuntu / Linux Mint (instala en `/opt/ai-games/atc`, crea `/usr/bin/atc`, entrada en el menú de aplicaciones e icono).
  - `ATC-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-ATC.bat` / `Desinstalar-ATC.bat` (instala en `%LOCALAPPDATA%\AI-Games\ATC`, crea accesos directos en Menú Inicio y Escritorio y registra desinstalación).
  - Para un único `.exe` con asistente Inno Setup 6 en Windows, consulta `../packaging/windows/atc-setup.iss` o el workflow `.github/workflows/release-atc.yml`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y paquete Windows desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Si quieres usar un binario específico de Godot 4.5 .NET (mono), pasa `GODOT_BIN=/ruta/a/godot-mono`.
