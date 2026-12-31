# Documento de Diseño de Juego (GDD) — ASTEROIDES — Gravedad Cero v1.0.0

## Visión general

Arcade espacial táctico centrado en la sensación física de **inercia newtoniana 0G real**: la nave conserva indefinidamente su momento lineal al soltar los propulsores y obliga al piloto a anticipar giros, contra-empuje y frenado inercial.

## Mecánicas principales

- **Espacio toroidal `1920×1080`:** cualquier entidad (nave, asteroide, proyectil, potenciador, partícula) que cruza un borde reaparece por el lado opuesto.
- **Propulsión omnidireccional:** 4 direcciones y diagonales normalizadas (`↑↓←→` / `WASD`). La proa apunta por defecto a la última dirección de empuje; opcionalmente se puede activar puntería desacoplada con ratón.
- **Freno inercial (`Shift`):** desacelera activamente contra el vector velocidad hasta detener la nave.
- **Asistencia inercial opcional:** aplica arrastre suave cuando no hay empuje (útil para el modo Práctica).
- **Fragmentación y conservación de momento lineal:**
  - `Colosal (r=78)` → `2..3 Grande (r=52)` → `2..3 Mediano (r=30)` → `2..3 Pequeño (r=16)` → destruido.
  - Los impulsos de dispersión relativos se balancean para sumar cero, preservando $\vec{v}_{padre}$ en el centro de masa de los fragmentos.

## Tipos de asteroides

| Tipo | Propiedad distintiva | Puntos de vida | Comportamiento especial |
|---|---|---|---|
| `Rocoso` | Estándar | 1 | Fragmentación clásica |
| `Metálico` | Blindado | 4 / 3 / 2 / 2 | Grietas progresivas según `DamageRatio` |
| `Helado` | Rápido (1.45×) | 1 | Deja estela azul cristalina |
| `Volátil` | Inestable | 1 | Onda expansiva (`r=220`) con reacción en cadena |

## Potenciadores

- `DobleDisparo` (`2X`): cañones gemelos paralelos por 10 s.
- `LaserPerforante` (`PF`): atraviesa múltiples asteroides en línea por 10 s.
- `EscudoExtra` (`ES`): restaura el escudo y otorga breve invulnerabilidad.
- `PulsoChoque` (`PC`): onda repulsiva radial que aleja asteroides cercanos.

## Escudo, vidas, combos y modos

- **Vidas:** 3 vidas (infinitas en `Práctica`).
- **Escudo regenerable:** absorbe 1 impacto y se regenera en 14 s (2× más rápido en `Práctica`).
- **Combo:** cada impacto consecutivo suma combo y escala el multiplicador (`x1` a `x5`). Un proyectil que expira sin impactar reinicia el combo.
- **Modos:** `Oleadas` (descanso de 2 s entre oleadas y spawn seguro ≥ 280 u de la nave), `Infinito` y `Práctica`.
