# Arquitectura — Pong — Duelo Arcade v1.0.0

## Separación de capas

- **`src/Pong.Simulation/`** (biblioteca .NET 8 pura, cero dependencias de Godot):
  - `Vec2.cs`: vector 2D inmutable en doble precisión.
  - `PongModels.cs`: enums (`PongMode`, `AiDifficulty`, `PongModifier`, `PongWinner`, `PongEventType`) y records de entrada, estado, eventos y resumen.
  - `PongSession.cs`: motor físico fijo a **120 Hz** con sub-stepping, rebote angular continuo, efecto *English*, IA justa en 4 niveles, modificadores arcade y generación determinista de `PongSnapshot` / `PongSummary`.
- **`tests/Pong.Simulation.Tests/`** (xUnit):
  - Suite determinista verificando paredes, ángulos ±60°, efecto *English*, aceleración por rally, pausa y dirección del saque, IA justa, entrada 2P, los 4 modificadores, objetivos de puntaje, récord de rally, determinismo por semilla, sub-stepping y resumen.
- **`src/Pong.Godot/` + `Main.cs`** (capa visual e interacción Godot 4.5 .NET):
  - `GameTheme.cs`: 3 paletas y construcción de `Theme`.
  - `UserSettings.cs`: persistencia en `user://pong_settings.cfg`.
  - `TacticalAudio.cs`: síntesis procedural con `AudioStreamGenerator`.
  - `CourtCanvas.cs`: renderizado vectorial retro de cancha, marcador 7 segmentos, estelas, chispas, bumpers, portales e indicador de *spin*.
  - `ScreenStackOverlays.cs`: pila de pantallas (`MainMenu`, `PauseSettings`, `Instructions`, `Credits`, `Summary`).
  - `Main.cs`: bucle fijo 120 Hz, lectura de teclado (1P y 2P) y atajos globales.

## Empaquetado

- Linux: `packaging/build-linux-deb.sh` → `build/installers/pong_1.0.0_amd64.deb`.
- Windows: `packaging/build-windows-package.sh` → `build/installers/Pong-Windows-1.0.0-x64.zip` y script Inno Setup `packaging/windows/pong-setup.iss`.
