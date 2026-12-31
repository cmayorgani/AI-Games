# Carpeta de Builds e Instaladores de Run Horse v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios **están excluidos de Git** mediante `.gitignore` y se distribuyen mediante **GitHub Releases**.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`RunHorse-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x86_64 (`RunHorse-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `run-horse_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint (`/opt/ai-games/run-horse`, `/usr/bin/run-horse`, entrada `.desktop` e icono SVG).
  - `RunHorse-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-RunHorse.bat` y `Desinstalar-RunHorse.bat`.
  - Para un instalador Inno Setup 6 `.exe`, usa `../packaging/windows/run-horse-setup.iss`.

## Comandos

```bash
./scripts/build.sh sim-only    # pruebas xUnit + compilación Release C# y Godot C#
./scripts/build.sh linux       # exporta Linux x86_64
./scripts/build.sh windows     # exporta Windows 11 x86_64
./scripts/build.sh installers  # empaqueta .deb y .zip desde builds existentes
./scripts/build.sh all         # todo en un paso
```

Puedes especificar manualmente el ejecutable de Godot con `GODOT_BIN=/ruta/a/godot-mono`.
