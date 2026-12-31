# Checklist de Calidad — BrickBreaker v1.0.0

- [x] `project.godot` con `assembly_name="BrickBreaker"`, `version="1.0.0"`, `1920×1080`, `canvas_items`, `expand`, `gl_compatibility` e icono SVG.
- [x] `BrickBreaker.sln` con los 3 proyectos (`BrickBreaker`, `BrickBreaker.Simulation`, `BrickBreaker.Simulation.Tests`).
- [x] Simulación pura 120 Hz sin dependencias de Godot.
- [x] 20 niveles arcade únicos con fortalezas blindadas en niveles 10 y 20.
- [x] Sub-stepping sin tunneling, rebote por zonas ±65° + English, guardia anti-bucle horizontal.
- [x] 5 tipos de ladrillo (`Standard`, `Armored`, `Indestructible`, `Explosive` 3×3, `PowerBrick`).
- [x] 7 cápsulas funcionales (`M`, `L`, `C`, `W`, `S`, `F` 8s, `E`).
- [x] 3 paletas accesibles, zoom global 100%–200%, `ReducedMotion`, `Muted`, `UseMousePaddle` persistidos en `user://brickbreaker_settings.cfg`.
- [x] Audio procedural con escala ascendente según la fila del ladrillo.
- [x] Overlays completos con `F1` toggle, créditos y pantalla de resumen (Victoria / Game Over).
- [x] Scripts de build y empaquetado nativo Linux (`.deb`) y Windows (`.zip` / `.iss` con GUID único `{{B71C4B20-8E5A-4D3F-9A1C-100000000011}}`).
- [x] Pruebas xUnit ≥ 18 y compilaciones Release con 0 errores y 0 warnings.
