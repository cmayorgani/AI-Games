# Especificación de Interfaz — Pac-Man — Laberinto Arcade v1.0.0

## 1. Barra superior (`HFlowContainer`)
- Estado en vivo: laberinto activo, nivel, puntuación, récord, vidas, modo global (`SCATTER` / `CHASE` / `FRIGHT` / indicador `ELROY`) y bolas restantes.
- Zoom global: botones `A-`, `Zoom %`, `A+` (rango `100%–200%`).
- Botones rápidos: `IA Overlay (T)`, `Pausa`, `Instrucciones (?)`, `Ajustes`.

## 2. Lienzo vectorial (`MazeCanvas`)
- `MouseFilter = Ignore` y `FocusMode = None` (capa puramente visual).
- Paredes neón redondeadas dependientes de vecinos.
- Energizers pulsantes (estáticos cuando `Movimiento reducido` está activo).
- Pac-Man con boca animada orientada al movimiento.
- Fantasmas con ojos direccionales, iniciales accesibles (`B`, `P`, `I`, `C`), estado asustado azul con parpadeo blanco de advertencia y modo `Eaten` (solo ojos).
- Overlay de IA opcional (`T`): líneas punteadas hacia la casilla objetivo real calculada por `GhostAi.ComputeTargetTile`, mira con inicial y línea de pivote de Inky.

## 3. Modales (`ScreenStackOverlays`)
- Envueltos en `ScrollContainer` con bloqueo de foco/ratón.
- **Menú principal:** selector de los 4 laberintos, toggle `Mostrar objetivos de IA`, zoom, Iniciar, Instrucciones (`F1`), Créditos.
- **Pausa y Ajustes:** selector de las 3 paletas (`Arcade Clásico 1980`, `Laberinto P31 (Verde)`, `Alto Contraste (Baja Visión)`), toggles de IA, movimiento reducido y silencio, zoom.
- **Instrucciones (`F1`):** guía completa en español incluyendo comportamiento de Blinky, Pinky, Inky y Clyde.
- **Créditos:** autoría, serie, licencia MIT y herramientas sin teléfono ni correo.
- **Resumen:** estadísticas de fin de partida y marca de nuevo récord.

## 4. Atajos de teclado
- `Flechas` / `WASD`: moverse (con búfer de giro)
- `T`: alternar overlay de objetivos de IA
- `P` / `Esc`: pausar / cerrar modal superior
- `R`: reiniciar nivel
- `F1`: abrir/cerrar instrucciones
- `Ctrl++` / `Ctrl+-` / `Ctrl+0`: zoom global
