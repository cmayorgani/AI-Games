# Checklist de Verificación — ROBOTS-WARS v1.0.0

## Migración y limpieza
- [x] Archivos Python heredados eliminados (`src/game.py`, `src/robots_wars.py`, `src/__pycache__`, `tests/test_game.py`).
- [x] Documentos heredados eliminados (`FLUJO_DE_DATOS.md`, `INFRAESTRUCTURA.md`, `INVESTIGACION.md`).
- [x] Todo contenido creado exclusivamente dentro de `/home/carlos/Desarrollo/AI-Games/ROBOTS-WARS/`.

## Estandarización Godot 4.5 .NET (ATC)
- [x] `project.godot` con `config_version=5`, `RobotsWars`, `1920x1080`, `canvas_items`, `expand`, `gl_compatibility`.
- [x] `Main.tscn` raíz `Control` apuntando a `res://Main.cs`.
- [x] `RobotsWars.csproj` con `Godot.NET.Sdk/4.5.0`, `net8.0`, `EnableDefaultCompileItems=false`, referencia a `RobotsWars.Simulation`.
- [x] `RobotsWars.sln` incluye los 3 proyectos (`RobotsWars`, `RobotsWars.Simulation`, `RobotsWars.Simulation.Tests`).
- [x] `export_presets.cfg` configurado para Linux y Windows `x86_64` con `embed_pck=true`.

## Simulación pura (`RobotsWars.Simulation`)
- [x] `ArenaMap` `25×17` con 4 salidas anchas (5 celdas), barreras destructibles, suelo electrificado, BFS y `HasLineOfSight`.
- [x] 5 clases hostiles (`Scout`, `Trooper`, `Heavy`, `Sniper` con telegraph de `1.2 s`, `EmpDrone`) + `SectorBoss` cada 5 salas.
- [x] Modos `Tactico` y `ClasicoArcade`, `PaceMode`, armas especiales, calor, dash, transiciones de sala, minimapa y AAR `SessionSummary`.

## Pruebas, compilación y empaquetado
- [x] `>= 14` pruebas unitarias xUnit (16 implementadas).
- [x] `scripts/build.sh`, `packaging/build-linux-deb.sh`, `packaging/build-windows-package.sh` con permisos `+x` y sintaxis bash válida.
- [x] `packaging/windows/` completo con AppId GUID `{{B842F910-6D7A-4C5E-8B2D-100000000004}}`.
- [x] `assets/robots-wars-icon.svg`, `README.md`, `CREDITS.md`, `build/README.md`, `docs/*.md`.
