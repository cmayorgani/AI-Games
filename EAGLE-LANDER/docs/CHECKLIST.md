# Checklist de Estandarización v1.0.0 — Eagle Lander

- [x] Eliminados archivos legacy Python (`src/eagle_lander.py`, `__pycache__`, `tests/test_game_math.py`) y docs obsoletos.
- [x] Estandarizado a Godot 4.5 .NET (`Godot.NET.Sdk/4.5.0`), C# `.NET 8`, `xUnit`.
- [x] `EagleLander.sln` creado con los 3 proyectos (`EagleLander`, `EagleLander.Simulation`, `EagleLander.Simulation.Tests`).
- [x] `project.godot`, `Main.tscn`, `export_presets.cfg` y `.gitignore` alineados al estándar ATC.
- [x] 5 astros reales implementados (`Luna`, `Europa`, `Marte`, `Titán`, `Tierra`).
- [x] 2 modos de vuelo (`ClasicoAsistido` y `SimulacionApollo`) + límites seguros + alarmas `1201`/`1202` + `PRO`.
- [x] `LanderCanvas` con minimapa superior, arco balístico, `PathHistory`, polvo `< 30 m`, niebla en Titán, olas/barcaza en Tierra y zoom manual.
- [x] `DskyPanel` con insignias `✓`/`▲`/`✕`, `Δv`, `THR`, `FUEL`, `Combustible infinito` y botón `PRO (Enter)`.
- [x] `ScreenStackOverlays` con Menú Principal, Pausa/Ajustes, Instrucciones (`F1`), Créditos y Resumen.
- [x] 3 paletas (`Apollo P31`, `Ámbar DSKY`, `Alto Contraste`) y persistencia en `user://eagle_lander_settings.cfg`.
- [x] Audio procedural con `AudioStreamGenerator` sin assets externos.
- [x] Icono SVG, `scripts/build.sh`, `packaging/build-linux-deb.sh`, `packaging/build-windows-package.sh` y scripts de Windows (Inno Setup GUID único).
- [x] Pruebas xUnit (>= 14) y compilaciones Release sin errores ni advertencias.
