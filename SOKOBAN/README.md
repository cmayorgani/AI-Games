# Sokoban — Maestro del Almacén

**Versión:** 1.0.0 · **Parte de la serie AI-Games**

Juego clásico de lógica y almacén estandarizado al stack de **ATC** (`Godot 4.5 .NET`, `C# .NET 8`, `xUnit`), con **100 niveles verificados** en 4 capítulos, detección de bloqueos (*deadlocks*) estáticos y dinámicos, **Undo/Redo ilimitado**, navegación **Click-to-Move (BFS)**, zoom global `100%–200%` para baja visión, 3 paletas visuales y audio procedural.

## Características principales

- **100 niveles únicos verificados** (4 capítulos × 25 niveles, de 1 a 5 cajas) con solución óptima verificada automáticamente mediante xUnit.
- **Editor de Niveles `.xsb` y verificador BFS:** accesible desde el menú principal, permite editar texto `.xsb` o pintar celdas con paleta (`#`, `@`, `$`, `.`, vacío), validar reglas (1 jugador, misma cantidad de cajas/metas, `≥1` caja), comprobar solubilidad con BFS (hasta `25,000` nodos) y probar el nivel al instante.
- **Replay de la última solución:** guarda `LastSolutionMoves` (`u/d/l/r`) al completar un nivel y ofrece reproducción paso a paso con el botón **«Replay»** en la pantalla de victoria y en el panel lateral.
- **Detección inteligente de *deadlocks*:** precalcula esquinas/paredes muertas (BFS inverso) y detecta bloqueos dinámicos mutuos en tiempo real, con botón rápido **«Deshacer bloqueo»**.
- **Click-to-Move (BFS) y ratón:** clic en cualquier casilla libre para caminar automáticamente con vista previa punteada; rueda del ratón para zoom exclusivo del tablero (`0.5x–2.5x`) y doble clic para restablecer.
- **Sistema de estrellas (`1★`–`3★`):** `★` completar, `★★` `≤ Par de Pasos`, `★★★` `≤ Par de Empujes` (máximo `300 ★`).
- **Accesibilidad:** zoom global `100%–200%` (`A- / Zoom % / A+` y `Ctrl++ / Ctrl+- / Ctrl+0`), 3 paletas (incluyendo **Alto Contraste**), diferenciación por forma + color (`✓` en meta, `✕` en bloqueo), *Movimiento Reducido*, audio procedural silenciable y guía integrada **`F1`**.

## Compilación y pruebas

```bash
# Solo pruebas y compilación Release (sin exportar)
./scripts/build.sh sim-only

# Build completo: pruebas + Release + Linux/Windows + instaladores (.deb / .zip)
./scripts/build.sh all
```

## Documentación

- [Diseño de juego (GDD)](docs/GDD.md)
- [Interfaz y accesibilidad](docs/INTERFAZ.md)
- [Arquitectura](docs/ARQUITECTURA.md)
- [Checklist de verificación](docs/CHECKLIST.md)
- [Créditos y herramientas](CREDITS.md)
- [Builds e instaladores](build/README.md)

## Autoría y licencia

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **Licencia:** MIT

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
