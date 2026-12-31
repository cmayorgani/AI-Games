# Arquitectura — Pinball — Mesa Arcade v1.0.0

## Separación de capas
1. **`Pinball.Simulation` (C# .NET 8 puro, sin dependencias de Godot)**
   - `Vec2.cs`: vector 2D inmutable en doble precisión (`Length`, `Normalized`, `Dot`, `Cross`, `DistanceTo`, `Rotate`).
   - `PinballModels.cs`: modelos de estado y configuración (`BallState`, `WallSegment`, `FlipperState`, `PopBumper`, `Slingshot`, `DropTarget`, `RolloverLane`, `TableDefinition`, `PinballEvent`, `PinballSummary`).
   - `TableCatalog.cs`: constructor geométrico validado de las 3 mesas (`neon-arcade`, `space-p31`, `classic-contrast`).
   - `PinballPhysics.cs`: paso fijo a **240 Hz** (`1/240 s`), colisión círculo-segmento con compuerta unidireccional (`OneWayNormal`), colisión bola-cápsula de flipper con velocidad angular real (`ω × r`), bumpers, slingshots, blancos abatibles y colisión elástica bola-vs-bola.
   - `PinballSession.cs`: máquina de reglas determinista por semilla, cola de eventos, multibola, Ball Save, Nudge/Tilt, Skill Shot, Bola Extra y resumen final.
2. **`Pinball.GodotUi` + `Main.cs` (Godot 4.5 .NET)**
   - Renderizado vectorial en `_Draw()`, audio procedural con `AudioStreamGenerator`, tema dinámico y modales accesibles.
3. **`Pinball.Simulation.Tests` (xUnit)**
   - 20 pruebas deterministas que validan física, colisiones, compuerta unidireccional, reglas, Ball Save, Tilt, Multibola y catálogo de mesas.
