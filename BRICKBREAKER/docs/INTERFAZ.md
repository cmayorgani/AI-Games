# Guía de Interfaz y Accesibilidad — BrickBreaker v1.0.0

## Estructura de pantalla
- **Barra superior:** `A-`, `Zoom %`, `A+`, resumen HUD (`NIVEL`, `PTS`, `RÉCORD`, `VIDAS`, `COMBO`), `Audio ON/OFF (M)`, `Pausa (P)`, `Reiniciar (R)`, `?` (Instrucciones `F1`), `Ajustes`.
- **Arena central:** tablero `1000 × 760` escalado dinámicamente con preservación de proporción, bordes nítidos, chips de temporizador para cápsulas activas y banners contextuales.
- **Overlays apilables (`ScreenStackOverlays`):**
  - Menú principal con selector de los **20 niveles**, toggle teclado/ratón y semilla.
  - Pausa y Ajustes (zoom, 3 paletas, ratón, movimiento reducido, silencio).
  - Instrucciones (`?` o `F1` con comportamiento toggle).
  - Créditos y herramientas.
  - Resumen de Victoria / Game Over.

## Paletas de accesibilidad
1. **Neón Arcade** — alto dinamismo sobre fondo índigo oscuro.
2. **Fósforo P31** — estética retro de monitor monocromo verde.
3. **Alto Contraste** — negro puro `#000000` y bordes blancos brillantes para baja visión.

## Atajos de teclado
- `← / →` o `A / D`: mover paleta.
- `Space`: lanzar bola o disparar cañones láser.
- `P` / `Esc`: pausar o cerrar overlay superior.
- `R`: reiniciar nivel actual.
- `M`: silenciar / activar audio procedural.
- `F1`: abrir / cerrar Instrucciones.
- `Ctrl++` / `Ctrl+-` / `Ctrl+0`: zoom global `100%–200%`.
