# Arquitectura — Centipede v1.0.0

## Separación de capas

Siguiendo el estándar **ATC** de la serie AI-Games:

1. **`src/Centipede.Simulation/`** (C# .NET 8 puro, sin Godot):
   - `CentipedeModels.cs`: tipos de datos (`GridPos`, `FireMode`, `GameEventKind`, `MushroomState`, `CentipedeSegment`, `SpiderState`, `FleaState`, `ScorpionState`, `Projectile`, `FloatingScore`, `SessionSummary`).
   - `CentipedeSession.cs`: bucle determinista de paso fijo (`maxSubStep = 1/60s`), RNG por semilla, colisiones barridas de proyectiles, IA de división, picada por veneno, enemigos especiales, oleadas y cola de eventos de audio (`ConsumeEvents()`).
2. **`src/Centipede.Godot/` + `Main.cs`** (Godot 4.5 .NET):
   - `GameTheme.cs`: 3 paletas + constructor `Theme` / `StyleBoxFlat`.
   - `UserSettings.cs`: persistencia en `user://centipede_settings.cfg`.
   - `TacticalAudio.cs`: sintetizador procedural con `AudioStreamGenerator`.
   - `GardenCanvas.cs`: renderizado vectorial 2D con respeto a `ReducedMotion`.
   - `ScreenStackOverlays.cs`: pila de modales accesibles con `ScrollContainer`.
   - `Main.cs`: orquestación de entradas, barra superior, audio, guardado de récord y ciclo de vida.
3. **`tests/Centipede.Simulation.Tests/`** (xUnit):
   - `CentipedeSimulationTests.cs`: 19 casos de prueba deterministas que cubren todas las reglas principales.
