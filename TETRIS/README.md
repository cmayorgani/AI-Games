# Tetris — Bloques Tácticos

**Versión:** 1.0.0  
**Serie:** AI-Games Series (#15)  
**Licencia:** [GNU GPL-3.0](LICENSE)

Juego clásico-táctico de bloques sobre **Godot 4.5 .NET**, **C# / .NET 8** y **xUnit**, con sistema de rotación **SRS** oficial (wall-kicks para `JLSTZ` y `I`), generador **7-Bag** determinista, **Hold**, **Ghost Piece**, detección de **T-Spin** (3 esquinas), bonificación **Back-to-Back (×1.5)**, **Combo**, **Perfect Clear**, y **3 modos de juego**: **Maratón**, **Sprint 40L** y **Ultra 2 Min**.

## Controles

| Acción | Teclas |
|---|---|
| Mover izquierda / derecha (DAS/ARR) | `←` / `→` o `A` / `D` |
| Soft Drop (`+1 pt/celda`) | `↓` o `S` |
| Hard Drop (`+2 pts/celda`) | `Espacio` |
| Rotar horario (CW) | `↑`, `W` o `X` |
| Rotar antihorario (CCW) | `Z` o `Q` |
| Hold (guardar pieza) | `C` o `Shift` |
| Pausa / Ajustes | `Esc` o `P` |
| Instrucciones | `F1` o botón `Instrucciones (?)` |
| Silenciar audio | `M` |
| Zoom global (`100%–200%`) | `A-` / `Zoom %` / `A+` o `Ctrl++ / Ctrl+- / Ctrl+0` |

## Accesibilidad

- **3 paletas:** `Neón Arcade`, `Game Boy Clásico` y `Alto Contraste (Baja Visión)`.
- **Patrones geométricos diferenciadores** en cada tetrominó (no depende solo del color).
- **Ghost Piece** activable/desactivable, **Movimiento Reducido** y audio procedural con silencio.

## Compilar, probar y empaquetar

```bash
./scripts/build.sh test
./scripts/build.sh all
```

Consulta [CREDITS.md](CREDITS.md) para atribución y herramientas.
