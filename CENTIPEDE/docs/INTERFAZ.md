# Interfaz y Accesibilidad — Centipede v1.0.0

## Estructura de pantalla

- **Barra superior adaptable (`HFlowContainer`)**: evita recortes al aplicar zoom del 150%–200%.
  - Controles de zoom global: `A-` / `Zoom %` / `A+`.
  - Telemetría compacta: Oleada, Puntos, Récord, Vidas, Hongos totales y en zona baja.
  - Selector de modo de disparo (`Clásico (1)` / `Rápido (3)`).
  - Acciones rápidas: `Pausa (P)`, `Reiniciar (R)`, `Instrucciones (?)`, `Ajustes`.
- **Lienzo vectorial (`GardenCanvas`)**: escalado proporcional al espacio disponible manteniendo celdas cuadradas limpias, divisor de zona del jugador, hongos con daño progresivo y popups flotantes de puntuación.
- **Superposiciones modales (`ScreenStackOverlays`)**: centradas dentro de `ScrollContainer` con bloqueo de foco/ratón hacia el fondo.

## Paletas de color

1. **Neón Arcade 1981** (predeterminada)
2. **Jardín Fósforo P31**
3. **Alto Contraste (Baja Visión)**

## Atajos de teclado

| Tecla | Acción |
| --- | --- |
| Flechas / `WASD` | Mover Bug Blaster |
| `Space` | Disparar |
| `P` / `Esc` | Pausar / Ajustes / Cerrar modal |
| `R` | Reiniciar con la misma semilla |
| `F1` | Abrir / cerrar instrucciones |
| `Ctrl++` / `Ctrl+-` / `Ctrl+0` | Zoom global `100%–200%` |
