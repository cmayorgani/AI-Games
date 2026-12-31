# Checklist v1.0.0 — Bubble Shot — Cañón Arcade

- [x] Estructura Godot 4.5 .NET (`project.godot`, `Main.tscn`, `BubbleShot.csproj`, `BubbleShot.sln` con 3 proyectos).
- [x] Simulación hexagonal pura 120 Hz (`HexGrid`, `LevelCatalog` 20 niveles, `BubbleShotSession`).
- [x] Mira predictiva compartida, *bank shots*, avalanchas cuadráticas, 4 especiales (`Bomb`, `Rainbow`, `LaserRow`, `ColorEraser`) y `Stone`.
- [x] Suite xUnit (`BubbleShot.Simulation.Tests`).
- [x] UI Godot accesible (3 paletas, símbolos geométricos, zoom `100%–200%`, `ReducedMotion`, audio procedural, `F1`, créditos).
- [x] Scripts de build y empaquetado nativo Linux (`.deb`) y Windows 11 (`.zip` / `.iss`).
- [x] Exportación Release Linux/Windows y prueba de humo estricta (`EXIT=0`, 0 errores).
- [x] Integración en `README.md`, `release-ai-games.yml` y `lanzar-linux.sh` (13 juegos).
