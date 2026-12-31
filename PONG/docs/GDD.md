# GDD — Pong — Duelo Arcade v1.0.0

## Visión

Reinterpretación fiel y ágil del clásico duelo arcade de palas, diseñada con física continua determinista a **120 Hz**, efecto **English** real y modificadores opcionales que mantienen intacta la legibilidad clásica.

## Bucle de juego

1. **Configuración previa**: elegir modo (`1P vs IA` o `2P Local`), dificultad IA (`Facil`, `Normal`, `Dificil`, `Maestro`), objetivo (`5/7/11/15`) y modificador (`ClasicoPuro`, `BumpersCentrales`, `MultibolaRally`, `PalasEncogibles`, `ParedesPortal`).
2. **Saque**: pausa clara de **0.9 s** con flecha direccional hacia quien concedió el punto y ángulo aleatorio **±18°** determinado por semilla.
3. **Rally**: cada golpe ajusta el ángulo continuamente (**±60°**), aplica efecto *English* según la velocidad vertical de la paleta e incrementa la velocidad hasta `MaxBallSpeed`.
4. **Puntuación y cierre**: al llegar al puntaje objetivo se muestra el resumen de victoria con estadísticas y opción de revancha rápida (`R`).

## Parámetros físicos principales

- Cancha virtual: `1280 × 720`
- Paso fijo: `1 / 120 s` con sub-stepping dinámico
- Palas: ancho `18`, altura base `120`, altura mínima segura `46`, velocidad `620 px/s`
- Bola: radio `11`, velocidad base `480 px/s`, velocidad máxima `1080 px/s`, `+38 px/s` por golpe
- Efecto *English*: límite `±1.65`, aceleración curva `520 px/s²`, decaimiento `0.35 / s`
- Multibola: se activa al alcanzar `8` golpes en un rally (máximo `2` bolas simultáneas)

## Modificadores arcade

- **Clásico Puro**: cancha tradicional sin alteraciones.
- **Bumpers Centrales**: dos obstáculos circulares elásticos en el eje vertical central (`y = 30 %` y `70 %`).
- **Multibola Rally**: genera una segunda bola al golpe número 8 del rally.
- **Palas Encogibles**: reduce la altura tras cada punto (`-8 px`) y cada 4 golpes (`-2 px`) hasta el mínimo seguro (`46 px`).
- **Paredes Portal**: los bordes superior e inferior envuelven verticalmente conservando la dirección vertical.
