# Checklist de Verificación — Pac-Man — Laberinto Arcade v1.0.0

- [x] Carpeta exclusiva `/home/carlos/Desarrollo/AI-Games/PACMAN` sin modificar `ATC`.
- [x] `project.godot` con `config_version=5`, `assembly_name="PacMan"`, `1920x1080`, `canvas_items`, `expand`, `gl_compatibility`.
- [x] `Main.tscn` raíz `Control` full-rect enlazado a `res://Main.cs`.
- [x] `PacMan.csproj` con `Godot.NET.Sdk/4.5.0`, `net8.0`, `EnableDynamicLoading=true`, `Nullable=enable`, `EnableDefaultCompileItems=false`.
- [x] `PacMan.sln` con los 3 proyectos agregados.
- [x] `export_presets.cfg` configurado para Linux y Windows con `embed_pck=true`.
- [x] `src/PacMan.Simulation/`: `GridModels.cs`, `MazeCatalog.cs` (4 laberintos `28×31`), `GhostAi.cs`, `PacManSession.cs`.
- [x] `src/PacMan.Godot/`: `GameTheme.cs` (3 paletas), `UserSettings.cs` (`user://pacman_settings.cfg`), `TacticalAudio.cs`, `MazeCanvas.cs`, `ScreenStackOverlays.cs`.
- [x] `Main.cs` con barra superior `HFlowContainer`, atajos (`WASD`/flechas, `T`, `P`/`Esc`, `R`, `F1`, `Ctrl++/-/0`).
- [x] Icono `assets/pacman-icon.svg`, scripts `scripts/build.sh`, `packaging/build-linux-deb.sh`, `packaging/build-windows-package.sh`.
- [x] Empaquetado Windows (`install-windows.ps1`, `Instalar-PacMan.bat`, `Desinstalar-PacMan.bat`, `pacman-setup.iss` con GUID único `{{A9C4E500-7B3D-4E8F-9A2C-100000000009}}`).
- [x] Documentación completa (`README.md`, `CREDITS.md`, `build/README.md`, `docs/{GDD,INTERFAZ,ARQUITECTURA,CHECKLIST}.md`).
- [x] Verificación final de `dotnet test`, `dotnet build -c Release` (solución + proyecto Godot) y `bash -n` — **34/34 pruebas superadas, 0 advertencias, 0 errores**.
