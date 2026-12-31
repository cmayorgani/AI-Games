# Checklist de Verificación — Sokoban v1.0.0

- [x] Proyecto Godot 4.5 .NET (`project.godot`, `Main.tscn`, `Sokoban.csproj`, `Sokoban.sln` con 3 proyectos)
- [x] **100 niveles únicos verificados** (4 capítulos × 25 niveles, 1 a 5 cajas)
- [x] Detección estática (reverse-pull BFS) y dinámica (freeze) de *deadlocks*
- [x] Undo/Redo ilimitado (incluyendo reinicios) y botón `Deshacer bloqueo`
- [x] *Click-to-Move* (BFS) con vista previa punteada y zoom del tablero con rueda + doble clic
- [x] Estándar AI-Games: zoom global `100%–200%`, 3 paletas (incluyendo Alto Contraste), Movimiento Reducido, audio procedural, `Instrucciones (?)` (`F1`), Créditos y Herramientas
- [x] Icono SVG, `scripts/build.sh`, instaladores Linux `.deb` y Windows `.zip` + `.iss`
- [ ] Verificación de compilación, xUnit (18/18), exportación nativa Linux/Windows, instaladores y smoke test
- [ ] Verificación visual interactiva en `1366×768` y `1920×1080`
