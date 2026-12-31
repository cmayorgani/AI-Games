# Checklist de Verificación — ASTEROIDES — Gravedad Cero v1.0.0

- [x] Estructura estandarizada al stack ATC (`Godot.NET.Sdk/4.5.0`, `net8.0`, `gl_compatibility`, `1920×1080`).
- [x] Simulación pura C# (`Asteroides.Simulation`) sin dependencias de Godot.
- [x] Inercia newtoniana 0G real, freno inercial (`Shift`) y asistencia inercial opcional.
- [x] Propulsión en 4 direcciones y diagonales (`↑↓←→` / `WASD`) + puntería opcional con ratón.
- [x] Fragmentación `Colosal → Grande → Mediano → Pequeño → destruido` con conservación del momento lineal.
- [x] Asteroides `Rocoso`, `Metalico` (multi-HP + grietas), `Helado` (veloz + estela) y `Volatil` (reacción en cadena).
- [x] Potenciadores `DobleDisparo`, `LaserPerforante`, `EscudoExtra` y `PulsoChoque`.
- [x] Escudo regenerable, 3 vidas, combos, récord y `SessionSummary`.
- [x] Audio procedural (`AudioStreamGenerator`) con silencio persistente.
- [x] 3 paletas tácticas, zoom global `100%–200%`, `Movimiento reducido`, modales `ScrollContainer` y toggle `F1`.
- [x] Suite xUnit (17 pruebas unitarias deterministas).
- [x] Icono SVG, scripts de build y empaquetado Linux `.deb` y Windows `.zip` + script Inno Setup con AppId GUID único.
- [x] Documentación completa (`README.md`, `CREDITS.md`, `build/README.md`, `docs/*.md`).
