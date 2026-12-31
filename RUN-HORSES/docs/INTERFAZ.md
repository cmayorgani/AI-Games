# INTERFAZ — Run Horse v1.0.0

## Estructura de pantalla
1. **Barra superior adaptable (`HFlowContainer`):** controles de zoom (`A-`, `Zoom %`, `A+`), estado de carrera/pista/fase, botón `Foto-Finish 0.5x` (al terminar), `Nueva (R)`, `Pausa`, `Instrucciones (?)` y `Ajustes`.
2. **Lienzo de pista (`TrackCanvas`):**
   - Superficie y clima diferenciados visualmente (charcos y lluvia diagonal sutil en `Húmedo`/`Barro`).
   - Marcadores de `800m`, `400m`, `200m`, arrancadero con dorsales de carril y meta a cuadros con línea láser.
   - Borde punteado animado alrededor del carril seleccionado (estático en `Movimiento reducido`).
   - Partículas de polvo/barro desactivadas en `Movimiento reducido`.
3. **Panel lateral (`RaceSidebar`):**
   - Tarjetas interactivas por caballo con color + patrón geométrico de seda, indicador de estado y borde punteado animado en selección.
   - Botón `SPRINT (Espacio)` en `Grand Prix Táctico`.
   - Tabla de clasificación acumulada de Copa/jugadores.
   - Relato en vivo en español (`RichTextLabel` con auto-scroll).
4. **Lupa flotante (`CardHoverPopup`):**
   - Al pasar el ratón sobre cualquier tarjeta muestra telemetría ampliada (`≥ 200%`) sin modificar el zoom global.
   - `MouseFilter = Ignore` y `FocusMode = None` para nunca bloquear clics.
5. **Modales (`ScreenStackOverlays`):**
   - Envueltos en `ScrollContainer` con trampa de foco/ratón: Menú principal, Pausa/Ajustes, Instrucciones (`F1`), Créditos y Resumen Foto-Finish.

## Paletas de accesibilidad
- **Hipódromo Clásico** (verde turf, acento ámbar dorado).
- **Nocturno Táctico** (azul noche, acento cian/amarillo).
- **Alto Contraste (Baja Visión)** (negro puro, bordes blancos, acentos amarillo/cian de máxima legibilidad).

Preferencias persistidas en `user://run_horse_settings.cfg`: `ui_scale`, `palette`, `reduced_motion`, `muted`.
