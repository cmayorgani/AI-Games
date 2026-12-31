# Diseño de Interfaz — Pinball — Mesa Arcade v1.0.0

## Distribución principal
- **Barra superior (`HFlowContainer`)**: estado resumido de mesa/puntos/bola/multiplicador, controles de zoom (`A-` / `Zoom %` / `A+`), `Pausa`, `Instrucciones (?)` y `Ajustes`. Se adapta sin recortar botones en zoom `150 %–200 %`.
- **Área central izquierda (`TableCanvas`)**: mesa vectorial `600×960` centrada con escalado proporcional, iluminación reactiva en bumpers/slingshots/targets/A-I-G, resorte visible del émbolo, estela metálica de bola, insignia `BALL SAVE`, alerta `TILT!` y sacudida suave al hacer *nudge*.
- **Panel derecho (`DmdPanel`)**: pantalla **Dot-Matrix Display (DMD)** con mensajes gigantes (`MULTIBOLA!`, `JACKPOT!`, `TILT!`, `BALL SAVED!`), marcador, récord, bola, multiplicador, indicadores `A-I-G`, 4 blancos abatibles, cuenta atrás de Ball Save, 3 pilotos de aviso de Tilt, medidor del émbolo y botones de lanzamiento/nudge.
- **Modales (`ScreenStackOverlays`)**: pila con bloqueo de foco/ratón y `ScrollContainer` para Menú Principal, Pausa/Ajustes, Instrucciones (`F1`), Créditos y Resumen de partida.

## Paletas de color
- **Neón Arcade 1985** (cian/magenta/ámbar sobre azul medianoche).
- **Estación P31 (Verde)** (fósforo táctico verde/cian).
- **Alto Contraste (Baja Visión)** (negro puro, blanco, amarillo y cian de máximo contraste).

## Persistencia (`user://pinball_settings.cfg`)
Guarda `ui_scale`, `palette`, `reduced_motion`, `muted` y `high_score`.
