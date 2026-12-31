# Diseño de Interfaz y Accesibilidad — Pong — Duelo Arcade

## Layout principal

- **Barra superior compacta**: título, estado activo (modo/meta/modificador), controles de zoom (`A-`, `%`, `A+`), silencio (`Audio ON/OFF`), ayuda (`?`) y pausa.
- **Cancha central (`CourtCanvas`)**: escala manteniendo relación 16:9 dentro del viewport `1920 × 1080`.
  - Marcador gigante retro de 7 segmentos de alto contraste.
  - Línea central discontinua y bordes diferenciados (parpadeantes/discontinuos en `ParedesPortal`).
  - Estelas de bola y chispas en colisión (desactivadas automáticamente con `Reducir movimiento`).
  - Halo y arco de rotación alrededor de la bola cuando tiene efecto *spin* activo.
  - Indicador de saque (`SAQUE 0.9s`) con flecha hacia el jugador receptor.

## Paletas incluidas (`GameTheme.cs`)

1. **CRT Retro Clásico**: fósforo verde oscuro con máxima nostalgia y legibilidad.
2. **Neón Cian/Magenta**: alto contraste cromático moderno diferenciando claramente Jugador 1 y Jugador 2/IA.
3. **Alto Contraste**: fondo negro puro, bordes blancos, palas cian/amarillo y bola blanca para baja visión.

## Accesibilidad y persistencia

- Zoom global **100 %–200 %** en pasos de `25 %` (`A-`, `A+`, `Ctrl++`, `Ctrl+-`, `Ctrl+0`).
- Toggle **Reducir movimiento** que elimina estelas, chispas y pulsos animados.
- Toggle **Silenciar audio** (`M`).
- Preferencias guardadas automáticamente en `user://pong_settings.cfg`.
- Ayuda rápida accesible desde `?` y tecla `F1` (toggle).
