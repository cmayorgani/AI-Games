# Arquitectura Técnica — ROBOTS-WARS v1.0.0

## Capas del proyecto

```text
ROBOTS-WARS/
├── project.godot                     # Godot 4.5 .NET (gl_compatibility, 1920x1080)
├── Main.tscn                         # Escena raíz Control -> res://Main.cs
├── Main.cs                           # Orquestación UI, teclado, zoom, foco y ciclo _Process
├── RobotsWars.csproj                 # Proyecto Godot.NET.Sdk/4.5.0 (net8.0)
├── RobotsWars.sln                    # Solución con los 3 proyectos .NET
├── export_presets.cfg                # Presets Linux y Windows x86_64 (embed_pck=true)
├── src/
│   ├── RobotsWars.Simulation/        # Dominio puro C# .NET 8 (sin dependencias de Godot)
│   │   ├── Vec2.cs                   # Vec2 y GridCoord
│   │   ├── ArenaMap.cs               # Mapa 25x17, salidas, barreras, eléctrico, BFS y HasLineOfSight DDA
│   │   ├── EnemyModels.cs            # 5 clases enemigas + SectorBoss con torretas
│   │   ├── CombatModels.cs           # Modos, armas, recogibles, jugador, eventos y AAR
│   │   └── RobotsSession.cs          # Bucle determinista, colisiones, calor, dash, transiciones y resumen
│   └── RobotsWars.Godot/             # Capa visual, audio y configuración Godot 4.5
│       ├── GameTheme.cs              # 3 paletas tácticas + Theme builder
│       ├── UserSettings.cs           # Persistencia user://robots_wars_settings.cfg
│       ├── TacticalAudio.cs          # Síntesis procedural con AudioStreamGenerator
│       ├── ArenaCanvas.cs            # Renderizado 2D procedural de la arena y entidades
│       ├── ChassisHudPanel.cs        # Panel lateral: paper-doll, calor, dash, armas y minimapa
│       └── ScreenStackOverlays.cs    # Pila modal con bloqueo de foco/ratón
├── tests/
│   └── RobotsWars.Simulation.Tests/  # Pruebas unitarias xUnit
├── assets/
│   └── robots-wars-icon.svg          # Icono vectorial
├── scripts/
│   └── build.sh                      # Orquestación test / build / export / installers
└── packaging/
    ├── build-linux-deb.sh            # Generador de paquete .deb amd64
    ├── build-windows-package.sh      # Empaquetador ZIP Windows 11 x64
    └── windows/                      # Scripts PowerShell/BAT e Inno Setup (.iss)
```

## Decisiones clave

- **Separación estricta**: `RobotsWars.Simulation` no referencia `GodotSharp`, lo que permite ejecutar las pruebas unitarias con `dotnet test` sin abrir el motor gráfico.
- **Determinismo**: cada partida recibe un `Seed` entero; tanto la generación de salas (`ArenaMap.Generate`) como el posicionamiento de hostiles son reproducibles.
- **Línea de visión DDA (`HasLineOfSight`)**: recorre celdas con stepping exacto de ejes y revisa diagonales en esquinas para evitar disparos hostiles a través de uniones sólidas.
- **Audio desacoplado**: la simulación encola eventos `AudioEventKind` que `Main.cs` drena y traduce en síntesis procedural en `TacticalAudio`.
- **Seguridad ante picos de FPS**: `Step(double dt)` acota `dt <= 0.05` para impedir túneles de colisión.
