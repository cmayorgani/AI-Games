# Checklist de Estándares — Pinball — Mesa Arcade v1.0.0

- [x] Carpeta exclusiva `/home/carlos/Desarrollo/AI-Games/PINBALL` sin modificar ATC.
- [x] `project.godot` con Godot 4.5 .NET, `1920x1080`, `canvas_items`, `expand`, `gl_compatibility`.
- [x] `Main.tscn` con nodo raíz `Control` full-rect vinculado a `res://Main.cs`.
- [x] `Pinball.csproj` (`Godot.NET.Sdk/4.5.0`, `net8.0`, `EnableDefaultCompileItems=false`, `Nullable=enable`).
- [x] `Pinball.sln` creado con `dotnet new sln` y los 3 proyectos agregados.
- [x] Simulación pura C# a **240 Hz** sin referencias a Godot.
- [x] 3 mesas distintas en `TableCatalog` (`neon-arcade`, `space-p31`, `classic-contrast`).
- [x] Flippers con `ω × r`, *cradling*, compuerta unidireccional, Multibola, Jackpot, `A-I-G` lane change, Ball Save 8 s, Nudge/Tilt y Bola Extra a 50,000 pts.
- [x] >= 18 pruebas xUnit pasando.
- [x] `export_presets.cfg`, icono SVG, scripts de build/empaquetado y archivos de Windows (incluido `pinball-setup.iss` con GUID único).
- [x] Documentación completa (`README.md`, `CREDITS.md`, `build/README.md`, `docs/*.md`).
