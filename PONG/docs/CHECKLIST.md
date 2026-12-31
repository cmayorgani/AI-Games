# Checklist de Calidad — Pong — Duelo Arcade v1.0.0

- [x] Estructura clonada del stack estándar de la serie AI-Games (Godot 4.5 .NET + C# .NET 8 + xUnit).
- [x] `Pong.sln` contiene los 3 proyectos (`Pong.csproj`, `Pong.Simulation.csproj`, `Pong.Simulation.Tests.csproj`).
- [x] Simulación pura a 120 Hz con sub-stepping sin dependencia de Godot.
- [x] Rebote en paleta continuo ±60° y efecto *English* dinámico con decaimiento y límite seguro.
- [x] Aceleración progresiva por rally con tope `MaxBallSpeed`.
- [x] Pausa de saque de 0.9 s con ángulo ±18° determinista hacia quien concedió el punto.
- [x] 4 niveles de IA justa (`Facil`, `Normal`, `Dificil`, `Maestro`).
- [x] Modo 2P Local simultáneo (`W/S` y `↑/↓`).
- [x] 4 modificadores arcade (`BumpersCentrales`, `MultibolaRally` a 8 golpes, `PalasEncogibles`, `ParedesPortal`) + `ClasicoPuro`.
- [x] Objetivos de puntaje `5/7/11/15`, récord de rally y `PongSummary`.
- [x] Suite xUnit ≥18 tests pasando en Release.
- [x] 3 paletas, zoom 100%–200%, `ReducedMotion`, `Muted` persistidos en `user://pong_settings.cfg`.
- [x] Audio procedural `AudioStreamGenerator` con tonos diferenciados.
- [x] Overlays completos (`MainMenu`, `PauseSettings`, `Instructions` con `F1`/`?`, `Credits`, `Summary`).
- [x] Scripts de build y empaquetado Linux `.deb` + Windows `.zip`/`.iss` con GUID único.
- [x] Sin binarios en Git (`.gitignore` configurado) y sin exportación `--export-release` en esta fase.
