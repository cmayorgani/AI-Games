# Tetris — Bloques Tácticos

**Versión:** 1.0.0  
**Serie:** AI-Games Series (#15)  
**Licencia:** [GNU GPL-3.0](LICENSE)

Juego clásico-táctico de bloques sobre **Godot 4.5 .NET**, **C# / .NET 8** y **xUnit**, con sistema de rotación **SRS** oficial (wall-kicks para `JLSTZ` y `I`), giro **180°**, generador **7-Bag** determinista, **Hold**, **Ghost Piece**, detección de **T-Spin** (3 esquinas), bonificación **Back-to-Back (×1.5)**, **Combo**, **Perfect Clear**, métricas **PPS / APM**, y **4 modos de juego**: **Maratón**, **Sprint 40L**, **Ultra 2 Min** y **Versus 2P Local**.

## Controles

| Acción | 1 Jugador | Versus 2P — J1 | Versus 2P — J2 |
|---|---|---|---|
| Mover izquierda / derecha (DAS/ARR) | `←` / `→` o `A` / `D` | `A` / `D` | `←` / `→` |
| Soft Drop (`+1 pt/celda`) | `↓` o `S` | `S` | `↓` |
| Hard Drop (`+2 pts/celda`) | `Espacio` | `Espacio` | `Enter` |
| Rotar horario (CW) | `↑`, `W` o `X` | `W` | `↑` |
| Rotar antihorario (CCW) | `Z` o `Q` | `Q` | `K` |
| Rotar 180° (kicks básicos) | `E` | `E` | `L` |
| Hold (guardar pieza) | `C` o `Shift` | `C` | `Shift` |
| Reinicio rápido | `R` | `R` | `R` |
| Pausa / Ajustes | `Esc` o `P` | `Esc` o `P` | `Esc` o `P` |
| Instrucciones | `F1` o `Instrucciones (?)` | `F1` | `F1` |
| Silenciar audio | `M` | `M` | `M` |
| Zoom global (`100%–200%`) | `A-` / `Zoom %` / `A+` o `Ctrl++ / Ctrl+- / Ctrl+0` | idem | idem |

## Versus 2P Local y métricas

- **PPS** (piezas por segundo) = `PiecesPlaced / max(0.5, ElapsedSeconds)`.
- **APM** (ataque por minuto) = `AttackSent * 60 / max(1, ElapsedSeconds)`.
- **Envío de basura:** Double=1, Triple=2, Tetris=4, T-Spin S/D/T=2/4/6, B2B `+1`, Combo bonus. Cancela basura entrante antes de enviarse al rival.
- Cada tablero muestra una barra roja lateral de basura entrante y filas grises con hueco determinista.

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
