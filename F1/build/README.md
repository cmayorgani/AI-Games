# Carpeta de Builds e Instaladores de F1 v1.0.0

Esta carpeta aloja las exportaciones nativas y los instaladores generados localmente.
Los binarios están excluidos de Git mediante `.gitignore`.

## Estructura de salidas

- `build/linux/` — binario nativo Linux x86_64 (`F1-Linux.x86_64`).
- `build/windows/` — binario nativo Windows 11 x64 (`F1-Windows.exe`).
- `build/installers/` — instaladores listos para distribuir:
  - `f1_1.0.0_amd64.deb` — instalador Debian / Ubuntu / Linux Mint.
  - `F1-Windows-1.0.0-x64.zip` — paquete Windows 11 con `Instalar-F1.bat` / `Desinstalar-F1.bat`.
  - `../packaging/windows/f1-setup.iss` — script Inno Setup 6 (`AppId={{F1A2B3C4-9D8E-4F7A-8B6C-100000000007}}`).
