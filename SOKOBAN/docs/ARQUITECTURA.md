# Arquitectura — Sokoban v1.0.0

Separación limpia en dos ensamblados (idéntica al estándar de **ATC**):

1. **`src/Sokoban.Simulation/` (`net8.0`, sin dependencias de Godot):**
   - `GridPos.cs`, `SokobanModels.cs`, `SokobanBoard.cs`
   - `DeadlockAnalyzer.cs`: detección estática por BFS inverso (*reverse-pull*) y detección dinámica recursiva (*freeze deadlocks*).
   - `Pathfinder.cs`: BFS sobre cuadrícula para *Click-to-Move*.
   - `LevelCatalog.cs`: 100 niveles únicos verificados (`soko-001`..`soko-100`).
   - `SokobanSession.cs`: estado, pila ilimitada Undo/Redo (incluyendo reinicios), cálculo de estrellas y pistas.
2. **`src/Sokoban.Godot/` + `Main.cs` (`Godot.NET.Sdk/4.5.0`):**
   - `GameTheme.cs`, `UserSettings.cs` (`user://sokoban_settings.cfg`), `TacticalAudio.cs` (`AudioStreamGenerator`).
   - `BoardCanvas.cs`, `SidebarPanel.cs`, `ScreenStackOverlays.cs`.
3. **`tests/Sokoban.Simulation.Tests/` (`xUnit`):** validación integral del motor y de los **100 niveles**.
