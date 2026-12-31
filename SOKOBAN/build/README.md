# Builds e instaladores de Sokoban v1.0.0

Los binarios compilados e instaladores están excluidos del repositorio Git mediante `.gitignore`.

Para regenerarlos localmente:

```bash
./scripts/build.sh all
```

Salidas esperadas:
- `build/linux/Sokoban-Linux.x86_64` (+ `data_Sokoban_linuxbsd_x86_64/`)
- `build/windows/Sokoban-Windows.exe` (+ `data_Sokoban_windows_x86_64/`)
- `build/installers/sokoban_1.0.0_amd64.deb`
- `build/installers/Sokoban-Windows-1.0.0-x64.zip`
