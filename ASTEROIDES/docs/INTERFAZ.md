# Especificación de Interfaz — ASTEROIDES — Gravedad Cero v1.0.0

## Estructura de pantalla

- **Barra superior (`HFlowContainer`):** evita recortes incluso con zoom al `200%`. Muestra modo, oleada, puntuación, combo, vidas, estado del escudo, conteo de rocas, controles de zoom (`A- / Zoom % / A+`), `Pausa`, `Instrucciones (?)` y `Ajustes`.
- **Lienzo central (`SpaceCanvas`):** renderizado vectorial puro de la arena `1920×1080` con relación de aspecto preservada, fondo estelar, vector de deriva punteado, llamas opuestas al empuje, escudo giratorio punteado, indicadores de amenaza en los bordes y explosiones con escombros y ondas expansivas.
- **Barra inferior de telemetría:** velocidad actual (`u/s`), modo físico (`0G PURO` / `ASIST`), puntería (`TECLADO` / `RATÓN`), récord y temporizadores de potenciadores activos.

## Paletas tácticas

1. **Espacio Neón Cian** (por defecto)
2. **Radar Fósforo P31**
3. **Alto Contraste (Baja Visión)**

## Modales y accesibilidad

Todos los modales (`ScreenStackOverlays`) usan `ScrollContainer` con captura de foco/ratón (`FocusBehaviorRecursive`, `MouseBehaviorRecursive`) para impedir fugas hacia el lienzo:

- **Menú Principal:** modo, semilla determinista, zoom global, asistencia inercial, puntería de ratón, iniciar, instrucciones y créditos.
- **Pausa y Ajustes (`P` / `Esc`):** zoom, paleta, asistencia inercial, puntería de ratón, movimiento reducido, silencio de audio, reanudar, reiniciar misma semilla, instrucciones, créditos y menú principal.
- **Instrucciones (`F1`):** guía completa en español con toggle directo (`IsInstructionsOnTop`).
- **Créditos:** autoría, licencia MIT y tecnología.
- **Resumen de partida:** estadísticas detalladas, precisión, reacciones en cadena, récord y botones de reinicio rápido.
