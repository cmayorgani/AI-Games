# Interfaz y Accesibilidad — ROBOTS-WARS v1.0.0

## Estructura de pantalla

1. **Barra superior (`HFlowContainer`)**: se adapta al zoom sin recortes. Muestra `ROBOTS-WARS v1.0.0`, sala actual (etiqueta `[JEFE]` en múltiplos de 5), hostiles restantes, puntuación, modo, estado de salidas, botones de zoom `A- / Zoom % / A+`, `Pausa (P)`, `Instrucciones (?)` y `Ajustes`.
2. **Arena central (`ArenaCanvas`)**: renderizado 2D escalado conservando la proporción `25×17` y las 4 salidas anchas de 5 celdas. Incluye:
   - Muros y barreras destructibles con líneas de grietas según daño (`CrackLevel`).
   - Casillas de suelo electrificado con brillo pulsante y símbolo de chispa.
   - Compuertas animadas (rojas con barrotes cuando están bloqueadas; verdes con flecha direccional cuando están abiertas).
   - Siluetas articuladas diferenciadas para jugador, 5 clases hostiles y Jefe de Sector con torretas orbitales.
   - Láser punteado de aviso de 1.2 s para el `Sniper`.
   - Anillo de escudo rotatorio discontinuo alrededor del jugador (congelado en `ReducedMotion`).
   - Explosiones expansivas, ondas EMP, recogibles y retícula opcional de ratón.
3. **Panel lateral derecho (`ChassisHudPanel`)**:
   - **Diagrama de chasis (*paper doll*)** con color por integridad, estado de escudo y barras segmentadas de casco.
   - Medidor de **calor del arma** con aviso de sobrecalentamiento.
   - Barra de recarga de **Impulso (`Shift`)**.
   - Selector de armamento (`1`–`4`) y contador de cargas EMP.
   - Selector de ritmo (`Deliberado / Normal / Intenso`).
   - **Minimapa del sector** con salas visitadas, sala actual y salas de jefe.

## Paletas tácticas (`GameTheme`)

1. **Ciber Cian** (predeterminada).
2. **Fósforo P31 (Verde)**.
3. **Alto Contraste (Baja Visión)**.

## Modales y foco (`ScreenStackOverlays`)

Todos los modales (`ShowMainMenu`, `ShowPauseSettings`, `ShowInstructions`, `ShowCredits`, `ShowSummary`) usan `ScrollContainer` con captura de foco/ratón (`FocusBehaviorRecursive` y `MouseBehaviorRecursive`) para impedir interacción accidental con el tablero en segundo plano.

## Accesibilidad

- Zoom global persistente `100% – 200%` (`user://robots_wars_settings.cfg`).
- Opción **Movimiento reducido** para congelar rotaciones, pulsos y parpadeos.
- Opción **Silenciar audio procedural**.
- Opción **Apuntado con ratón** desactivada por defecto para preservar el control clásico con teclado.
- Pérdida de foco (`NotificationApplicationFocusOut`) limpia todas las entradas activas.
