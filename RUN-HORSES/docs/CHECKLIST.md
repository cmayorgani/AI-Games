# CHECKLIST — Run Horse v1.0.0

- [x] Eliminados archivos heredados de Electron (`node_modules/`, `package*.json`, JS/HTML/CSS legacy, docs antiguos).
- [x] `project.godot`, `Main.tscn`, `RunHorse.csproj`, `RunHorse.sln` y `export_presets.cfg` alineados al estándar ATC (Godot 4.5 .NET, `net8.0`, `gl_compatibility`, `1920x1080`).
- [x] `HorseCatalog.cs` con 12 caballos (6 originales + 6 nuevos), 6 patrones de chaquetilla geométricos y soporte de nombres personalizados.
- [x] `TrackDefinition.cs` con 3 superficies, 3 condiciones climáticas y 3 distancias (`1000/1600/2400 m`).
- [x] `RunHorseSession.cs` con `SorteoJusto` CSPRNG Fisher-Yates sin sesgo, `GrandPrixTactico` (resistencia, estilos, rebufo, bonk, sprint), Copa 3/5 (`10-6-4-2-1`), multijugador local (1–6), Foto-Finish y narrador en español.
- [x] Pruebas unitarias xUnit (`>= 14`) cubriendo equidad estadística, mecánicas tácticas, superficies, distancias, copas, multijugador, foto-finish y relato.
- [x] UI Godot 4.5 con 3 paletas, persistencia `user://run_horse_settings.cfg`, audio procedural, lupa `≥ 200%`, borde punteado animado, partículas y replay Foto-Finish `0.5x`.
- [x] Scripts de build y empaquetado Linux `.deb` + Windows `.zip` / Inno Setup con GUID único `{{C593A210-7E4B-4D1F-9C3E-100000000005}}`.
- [x] Icono SVG `assets/run-horse-icon.svg` y documentación completa (`README.md`, `CREDITS.md`, `build/README.md`, `docs/*`).
- [x] Sin datos personales (teléfono/email) en metadatos.
