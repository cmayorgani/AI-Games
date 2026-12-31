# ARQUITECTURA — Run Horse v1.0.0

Estandarizada al stack de **ATC** (Godot 4.5 .NET + C# .NET 8).

## Separación de capas

```text
RUN-HORSES/
├── project.godot
├── Main.tscn / Main.cs
├── RunHorse.csproj
├── RunHorse.sln
├── export_presets.cfg
├── assets/
│   └── run-horse-icon.svg
├── src/
│   ├── RunHorse.Simulation/     # Dominio C# puro (sin dependencia de Godot)
│   │   ├── HorseCatalog.cs
│   │   ├── TrackDefinition.cs
│   │   ├── RaceModels.cs
│   │   └── RunHorseSession.cs
│   └── RunHorse.Godot/          # Capa visual, audio y accesibilidad Godot 4.5
│       ├── GameTheme.cs
│       ├── UserSettings.cs
│       ├── TacticalAudio.cs
│       ├── DashedBorderOverlay.cs
│       ├── TrackCanvas.cs
│       ├── CardHoverPopup.cs
│       ├── RaceSidebar.cs
│       └── ScreenStackOverlays.cs
├── tests/
│   └── RunHorse.Simulation.Tests/
│       └── RunHorseSimulationTests.cs
├── scripts/
│   └── build.sh
└── packaging/
    ├── build-linux-deb.sh
    ├── build-windows-package.sh
    └── windows/
        ├── install-windows.ps1
        ├── Instalar-RunHorse.bat
        ├── Desinstalar-RunHorse.bat
        └── run-horse-setup.iss
```

## Decisiones clave
- **Pureza de simulación:** `RunHorse.Simulation` solo usa BCL .NET 8 y `System.Security.Cryptography.RandomNumberGenerator`, permitiendo pruebas rápidas y confiables en xUnit.
- **Tiempo virtual vs. visual:** la simulación opera en segundos y metros reales (`1000m`, `1600m`, `2400m`), mientras `StepRealTime` escala la reproducción para mantener carreras ágiles.
- **Audio procedural:** `TacticalAudio` sintetiza fanfarria de arrancadero, golpe de compuerta, cascos dinámicos, aviso de sprint y campana/ovación de meta con `AudioStreamGenerator`.
- **Seguridad y estabilidad:** no hay procesos en segundo plano ni Electron/Node.js. Todos los overlays visuales puros usan `MouseFilter = Ignore` y `FocusMode = None`.
