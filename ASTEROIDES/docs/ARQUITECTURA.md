# Arquitectura Técnica — ASTEROIDES — Gravedad Cero v1.0.0

## Separación de capas

La solución (`Asteroides.sln`) sigue el estándar **ATC** de la serie AI-Games con 3 proyectos desacoplados:

```
Asteroides.sln
├── Asteroides.csproj                    (Capa Godot 4.5 .NET: UI, audio, render vectorial)
│   ├── Main.cs
│   └── src/Asteroides.Godot/
│       ├── GameTheme.cs                 (3 paletas + Theme Builder)
│       ├── UserSettings.cs              (Persistencia user://asteroides_settings.cfg)
│       ├── TacticalAudio.cs             (Sintetizador procedural AudioStreamGenerator)
│       ├── SpaceCanvas.cs               (Renderizado vectorial 2D)
│       └── ScreenStackOverlays.cs       (Pila de modales accesibles)
├── src/Asteroides.Simulation/           (Biblioteca C# pura, sin dependencias de Godot)
│   ├── Vec2.cs
│   ├── AsteroidModels.cs
│   ├── Ship.cs
│   ├── Projectile.cs
│   └── AsteroidesSession.cs
└── tests/Asteroides.Simulation.Tests/   (Suite determinista xUnit)
    ├── GlobalUsings.cs
    └── SimulationTests.cs
```

## Principios clave

- **Determinismo:** toda la lógica aleatoria usa `System.Random(seed)` dentro de `AsteroidesSession`.
- **Sub-stepping:** `Step(dt, input)` subdivide deltas grandes en pasos máximos de `1/60 s` para evitar túneles o saltos físicos.
- **Cola iterativa en reacciones en cadena:** `DamageAsteroid` usa una `Queue<>` explícita y captura vecinos previos a fragmentar para prevenir `InvalidOperationException`, desbordamiento de pila y autodestrucción instantánea de fragmentos hijos.
- **Eventos de audio desacoplados:** la simulación emite `AudioEvent` que `Main.cs` drena y reenvía a `TacticalAudio`.
- **Configuración segura:** `UserSettings` persiste preferencias en `user://asteroides_settings.cfg` con validación de rangos y fallback seguro.
