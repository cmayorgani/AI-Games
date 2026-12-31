# GDD — Centipede: Jardín Táctico v1.0.0

## Visión

Juego arcade táctico 2D fiel al diseño de 1981 en una grilla discreta de **28×30**, donde la lectura visual clara, la respuesta inmediata y la simulación determinista permiten partidas justas y rejugables por semilla.

## Espacio de juego

- Grilla lógica: `28` columnas (`0..27`) × `30` filas (`0..29`).
- Zona del jugador: últimas **6 filas** (`24..29`), demarcada con una línea punteada sutil y tinte de fondo.
- Bug Blaster bloqueado por colisión con hongos (con deslizamiento en el eje libre) y restringido estrictamente a `y ∈ [24, 29]`.

## Entidades y puntuación

| Entidad | Comportamiento | Puntuación |
| --- | --- | --- |
| Hongo normal | `4 HP`, muescas visuales progresivas | `+1` al destruir; `+5` al regenerar entre vidas |
| Hongo envenenado | Creado por el escorpión; provoca picada vertical en la cabeza | `+5` al curar/regenerar entre vidas |
| Segmento de cuerpo | Crea hongo normal y promueve al segmento posterior a nueva cabeza | `+10` |
| Cabeza de ciempiés | Crea hongo normal en su celda | `+100` |
| Pulga | Aparece si hay `< 5` hongos en la zona baja; siembra hongos; `2 HP`, acelera al 1er impacto | `+200` |
| Araña | Rebota en diagonal en la zona del jugador y devora hongos | `300` (lejos) / `600` (media) / `900` (quemarropa) |
| Escorpión | Cruza filas `4..18` envenenando hongos normales | `+1000` |

## Reglas de progresión

- Vidas iniciales: `3`.
- Vida extra: cada `10,000` puntos.
- Oleadas: eliminar todas las cadenas incrementa la oleada, acelera el paso del ciempiés y agrega cabezas independientes extra.
- Regeneración entre vidas: al perder una vida (y si aún quedan vidas o al contabilizar el resumen), todo hongo dañado o envenenado vuelve a `4 HP` sano otorgando `+5 pts` cada uno.

## Modos de disparo

- `ClasicoArcade`: máximo `1` proyectil activo simultáneamente en pantalla.
- `ModernoRapido`: hasta `3` proyectiles simultáneos.
