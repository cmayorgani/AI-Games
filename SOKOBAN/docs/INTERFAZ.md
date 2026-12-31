# Interfaz y Accesibilidad — Sokoban v1.0.0

- **Resolución base:** `1920×1080` (`canvas_items`, `expand`, compatible desde `1366×768`).
- **Barra superior (`HFlowContainer`):** estado del nivel (`Nv. X/100`), zoom global (`A- / Zoom % / A+`), `Niveles (L)`, `Deshacer (Z)`, `Reiniciar (R)`, `Instrucciones (?)` (`F1`), `Ajustes`.
- **Tablero central (`BoardCanvas`):**
  - Diferenciación por forma y color: meta con rombo, caja con cruceta, caja en meta con **`✓`**, caja bloqueada con borde rojo e icono **`✕`**.
  - Anillo punteado giratorio alrededor del operario (estático si *Movimiento Reducido* está activo).
  - *Click-to-Move* con ruta BFS punteada, rueda para zoom exclusivo del tablero (`0.5x–2.5x`) y doble clic para restablecer.
- **Panel derecho (`SidebarPanel`):** capítulo/nivel, métricas (Pasos, Empujes, Metas, Par, Tiempo, Estrellas `X/300`), alerta de *Deadlock* con botón `Deshacer bloqueo`, controles tácticos y lista rápida del capítulo (25 niveles).
- **Paletas:** *Almacén Industrial*, *Logística Espacial P31 (Verde)* y *Alto Contraste (Baja Visión)*.
