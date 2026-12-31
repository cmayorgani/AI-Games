# Arquitectura — Paratrooper v1.0.0

Licencia: **GNU GPL-3.0**

```text
PARATROOPER/
├── Main.tscn / Main.cs                         # Bucle principal (120 Hz) y enrutado de entrada
├── Paratrooper.csproj / Paratrooper.sln        # Solución con los 3 proyectos
├── src/
│   ├── Paratrooper.Simulation/                 # Lógica pura .NET 8 (sin Godot)
│   │   ├── Vec2.cs
│   │   ├── ParatrooperModels.cs
│   │   └── ParatrooperSession.cs
│   └── Paratrooper.Godot/                      # UI, renderizado y audio (namespace Paratrooper.GodotUi)
│       ├── GameTheme.cs
│       ├── UserSettings.cs
│       ├── TacticalAudio.cs
│       ├── SkyCanvas.cs
│       └── ScreenStackOverlays.cs
├── tests/Paratrooper.Simulation.Tests/         # Suite xUnit (24 pruebas)
├── packaging/                                  # Linux .deb y Windows .zip / Inno Setup .iss
└── scripts/build.sh                            # Automatización test/build/export/installers
```

## Separación de capas
- `Paratrooper.Simulation` no referencia `GodotSharp`, permitiendo pruebas deterministas ultrarrápidas en xUnit.
- `Main.cs` mantiene un acumulador de paso fijo `FixedDt = 1/120 s` y consume snapshots inmutables en `SkyCanvas`.
