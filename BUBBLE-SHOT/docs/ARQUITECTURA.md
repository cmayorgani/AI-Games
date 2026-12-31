# Arquitectura — Bubble Shot v1.0.0

## Separación limpia en 3 proyectos (`BubbleShot.sln`)
1. `src/BubbleShot.Simulation/`: lógica pura en C# / .NET 8 (sin dependencias de Godot), determinista por semilla a 120 Hz.
   - `Vec2.cs`, `BubbleModels.cs`, `HexGrid.cs`, `LevelCatalog.cs`, `BubbleShotSession.cs`.
2. `tests/BubbleShot.Simulation.Tests/`: suite xUnit que verifica grilla hexagonal, los 20 niveles, predicción de mira, *bank shots*, avalanchas, burbujas especiales, presión del techo, victoria/derrota y determinismo.
3. `BubbleShot.csproj` (`Main.cs` + `src/BubbleShot.Godot/`, namespace `BubbleShot.GodotUi`):
   - `GameTheme.cs`, `UserSettings.cs`, `TacticalAudio.cs`, `ArenaCanvas.cs`, `ScreenStackOverlays.cs`, `Main.cs`.

## Invariantes de estabilidad
- `StepRay()` es compartido entre `ComputeAimPreview()` y `AdvanceProjectile()` para que la burbuja fantasma y el disparo real coincidan.
- En `Main._Ready()`, `_overlays` se instancia y agrega al árbol antes de invocar `ApplyPalette()` y `ApplyUiScale()`.
- Overlays visuales usan `MouseFilter = Ignore` y `FocusMode = None`.
