# Arquitectura Técnica — Eagle Lander (`v1.0.0`)

## Principio de separación
La solución sigue la convención de **ATC** en la serie AI-Games: dominio puro en C# `.NET 8` desacoplado de la capa visual en **Godot 4.5 .NET**.

```text
EagleLander.sln
├── src/EagleLander.Simulation/        # Física pura, terreno, modelos y reglas (net8.0)
├── tests/EagleLander.Simulation.Tests/ # Pruebas xUnit sin dependencia del motor gráfico
└── EagleLander.csproj                 # Godot.NET.Sdk/4.5.0 (Main.cs + src/EagleLander.Godot/)
```

## Módulos de `EagleLander.Simulation`
- `Vec2`: vector 2D inmutable en doble precisión.
- `CelestialBody`: catálogo de los 5 astros reales con gravedad, empuje, límites seguros, arrastre, viento, niebla y paleta ambiental.
- `TerrainGenerator`: generación determinista por semilla de `10000` unidades lógicas con 3–5 pads horizontales (`x1`/`x2`/`x3`) y barcazas móviles en Tierra.
- `LanderModels`: enums (`FlightControlMode`, `LanderPhase`, `ProgramAlarm`), `LandingPad`, `BallisticPoint`, `ControlInput` y `SessionSummary`.
- `LanderSession`: bucle de paso fijo `1/120 s`, masa variable, ecuación de Tsiolkovsky, controles Clásico/Apollo, alarmas `1201`/`1202`, polvo `< 30 m`, `PathHistory`, arco balístico, puntuación y resumen.

## Módulos de `EagleLander.Godot`
- `GameTheme`: 3 paletas tácticas + generación de `Theme` y `StyleBoxFlat`.
- `UserSettings`: persistencia en `user://eagle_lander_settings.cfg`.
- `TacticalAudio`: síntesis procedural con dos `AudioStreamGenerator` (motor continuo + efectos).
- `LanderCanvas`: renderizado 2D, minimapa, cámara adaptativa + zoom manual por rueda/doble clic.
- `DskyPanel`: panel lateral de telemetría AGC/DSKY con `PRO` y `Combustible infinito`.
- `ScreenStackOverlays`: pila de modales con `ScrollContainer` y aislamiento de entrada.
- `Main.cs`: raíz de la escena, barra superior `HFlowContainer`, bucle físico con acumulador y atajos de teclado.
