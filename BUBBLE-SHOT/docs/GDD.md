# GDD — Bubble Shot — Cañón Arcade v1.0.0

## Visión
Puzzle shooter hexagonal de alta precisión inspirado en *Puzzle Bobble / Bust-a-Move*, con enfoque en **tiros con rebote (*bank shots*)**, **avalanchas cuadráticas**, **burbujas especiales tácticas** y **accesibilidad total** (símbolos geométricos + alto contraste + zoom 100%–200%).

## Mecánicas principales
1. **Grilla hexagonal (`HexGrid`):** `R = 24`, `D = 48`, `RowHeight = 24·√3 ≈ 41.57`, tablero `384 × 600`, `8` columnas en filas pares y `7` en impares (`TopRowParity` dinámico).
2. **Disparo y mira predictiva:** ángulo limitado a `[-78°, +78°]`, velocidad `860 u/s`, sub-stepping `≤ 6 u`. `ComputeAimPreview()` reutiliza el mismo `StepRay()` del proyectil real.
3. **Coincidencia Match-3+ y especiales:**
   - `Normal`: BFS por color (`≥ 3`).
   - `Rainbow`: comodín que enlaza grupos adyacentes de distintos colores.
   - `Bomb`: explosión radial (`2.2·D`) que destruye incluso `Stone`.
   - `LaserRow`: despeja toda la fila horizontal (incluyendo `Stone`).
   - `ColorEraser`: borra todas las burbujas del color objetivo.
4. **Avalanchas:** BFS de anclaje desde la fila `0`; las islas flotantes se desprenden (`FallingBubbles`) con gravedad `980 u/s²` y puntuación `200·n + 50·n·(n-1)/2`.
5. **Presión del techo:** al encadenar disparos sin eliminar burbujas, `ShotsUntilDrop` decrece hasta `0` (`CeilingOffsetY += RowHeight` en Puzzle o `PrependRow` en Infinito).
6. **20 niveles en 4 capítulos:**
   - Cap. 1: *Academia del Cañón* (1–5)
   - Cap. 2: *Maestría de Rebotes* (6–10)
   - Cap. 3: *Fortaleza de Piedra* (11–15)
   - Cap. 4: *Gran Maestro* (16–20)
