# Especificación de Interfaz — Eagle Lander (`v1.0.0`)

## Dirección visual y paletas
Consola retro-futurista de vuelo con alto contraste e inspiración en el Apollo Guidance Computer (AGC / DSKY). Incluye tres paletas seleccionables desde **Ajustes**:

1. **Apollo P31 (Verde):** fósforo verde táctico sobre fondo espacial oscuro.
2. **Ámbar DSKY:** tonos ámbar cálidos de baja fatiga visual.
3. **Alto Contraste (Baja Visión):** negro absoluto, bordes blancos puros y acentos saturados.

## Composición de pantalla (`1920x1080` adaptable)
- **Barra superior (`HFlowContainer`):** título y estado, botones `A- / Zoom % / A+`, selector rápido de astro, selector de modo (`Clásico` / `Apollo`), `Iniciar`/`Reiniciar`, `Pausa`, `Instrucciones (?)` y `Ajustes`.
- **Lienzo principal (`LanderCanvas`):**
  - Cielo con gradiente y tinte atmosférico propio de cada astro.
  - Minimapa superior con perfil completo (`0..10000`), plataformas y flecha guía al pad más cercano.
  - Terreno determinista con cresta nítida, océano/metano con olas y barcaza oscilante en Tierra.
  - Pads con balizas parpadeantes y etiquetas `PAD x1 / x2 / x3`.
  - `PathHistory` + arco balístico predictivo punteado.
  - Pluma de polvo de regolito `< 30 m` AGL, niebla atmosférica en Titán y LEM vectorial con llama proporcional al empuje y ráfagas RCS.
- **Consola lateral (`DskyPanel`):** `ALT`, `VSPD`, `HSPD`, `ANG`, `THR`, `FUEL / Δv`, viento, indicador de alarma `1201`/`1202` + botón `PRO (Enter)` y casilla `Combustible infinito`.
- **Modales (`ScreenStackOverlays`):** `ScrollContainer` con bloqueo de foco/ratón para Menú Principal, Pausa/Ajustes, Instrucciones (`F1`), Créditos y Resumen de Misión.

## Accesibilidad
- **Forma + color:** `✓` (seguro), `▲` (precaución) y `✕` (fuera de límite) acompañan siempre a los indicadores críticos.
- **Zoom global (`100%–200%`):** persistido en `user://eagle_lander_settings.cfg` (`Ctrl++` / `Ctrl+-` / `Ctrl+0`).
- **Movimiento reducido:** reduce partículas de explosión, desactiva polvo continuo y parpadeo de estrellas/balizas.
- **Audio opcional:** silenciable desde Ajustes; ningún estado crítico depende solo del sonido.
