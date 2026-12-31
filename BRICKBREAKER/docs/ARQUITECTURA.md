# Arquitectura — BrickBreaker v1.0.0

El proyecto separa estrictamente la lógica determinista de la presentación en Godot 4.5 .NET:

```text
BRICKBREAKER/
├── BrickBreaker.sln
├── BrickBreaker.csproj
├── project.godot
├── Main.tscn / Main.cs
├── src/
│   ├── BrickBreaker.Simulation/     # .NET 8 puro (sin Godot), 120 Hz
│   │   ├── Vec2.cs
│   │   ├── BrickModels.cs
│   │   ├── LevelCatalog.cs          # 20 niveles arcade
│   │   └── BrickBreakerSession.cs   # Sub-stepping, English, combos, 7 cápsulas
│   └── BrickBreaker.Godot/          # Namespace BrickBreaker.GodotUi
│       ├── GameTheme.cs
│       ├── UserSettings.cs          # user://brickbreaker_settings.cfg
│       ├── TacticalAudio.cs         # AudioStreamGenerator procedural
│       ├── ArenaCanvas.cs           # Render vectorial accesible
│       └── ScreenStackOverlays.cs   # Menú, pausa, F1, créditos, resumen
└── tests/
    └── BrickBreaker.Simulation.Tests/
        └── BrickBreakerSimulationTests.cs
```

## Decisiones clave
- **Sub-stepping adaptativo:** entre 2 y 16 sub-pasos por tick de 120 Hz para que la bola no avance más de `0.45 × BallRadius` por iteración.
- **Determinismo total:** `Random(seed)` gobierna la probabilidad de cápsulas y ángulos iniciales; dos sesiones con la misma semilla y entradas producen estados idénticos.
- **Cero dependencias de Godot en `BrickBreaker.Simulation`:** permite ejecutar toda la batería de pruebas xUnit en CLI sin motor gráfico.
- **Namespace `BrickBreaker.GodotUi`:** evita colisiones léxicas con el namespace global `Godot`, siguiendo la convención estándar de `AI-Games`.
