# Arquitectura Técnica — Pac-Man — Laberinto Arcade v1.0.0

## Separación de capas (estándar ATC)

```
PACMAN/
├── PacMan.sln
├── PacMan.csproj                    # Host Godot 4.5 .NET (gl_compatibility, 1920x1080)
├── project.godot
├── Main.tscn / Main.cs              # Orquestador UI, entradas, zoom y bucle principal
├── export_presets.cfg               # Linux x86_64 y Windows Desktop x86_64 (embed_pck=true)
├── src/
│   ├── PacMan.Simulation/           # Dominio puro .NET 8 (SIN dependencia de Godot)
│   │   ├── GridModels.cs            # GridPos, Direction, TileKind, GhostId, MazeDefinition
│   │   ├── MazeCatalog.cs           # 4 laberintos 28×31 validados
│   │   ├── GhostAi.cs               # Targeting auténtico 1980 (fuente única de verdad)
│   │   └── PacManSession.cs         # Bucle determinista, oleadas, combos, frutas, resumen
│   └── PacMan.Godot/                # Capa visual, audio y persistencia Godot 4.5
│       ├── GameTheme.cs             # 3 paletas accesibles y Theme/StyleBoxFlat
│       ├── UserSettings.cs          # user://pacman_settings.cfg
│       ├── TacticalAudio.cs         # AudioStreamGenerator procedural arcade
│       ├── MazeCanvas.cs            # Renderizado vectorial + overlay IA en vivo
│       └── ScreenStackOverlays.cs   # Pila modal con ScrollContainer y trap de foco
└── tests/
    └── PacMan.Simulation.Tests/     # Suite xUnit (34 casos de prueba)
```

## Principios clave
1. **Fuente única de verdad:** `GhostAi.ComputeTargetTile` alimenta tanto la navegación real de los fantasmas como el overlay visual `MazeCanvas` y las pruebas xUnit.
2. **Determinismo:** `PacManSession` recibe `int seed` y usa un `Random` propio para decisiones en modo `Frightened`.
3. **Sin dependencias externas de assets:** gráficos vectoriales procedurales y audio sintetizado con `AudioStreamGenerator`.
4. **Build reproducible:** `./scripts/build.sh` sigue exactamente el estándar de la serie `AI-Games`.
