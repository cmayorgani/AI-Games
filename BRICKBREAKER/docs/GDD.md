# GDD — BrickBreaker: Muro Arcade (`v1.0.0`)

## Visión general
Rompeladrillos arcade determinista con respuesta táctil precisa a **120 Hz**, 20 niveles con curva de dificultad creciente (fortalezas blindadas destacadas en los niveles 10 y 20), 5 tipos de ladrillo diferenciables por forma y color, y 7 cápsulas clásicas y modernas.

## Reglas fundamentales
- **Arena lógica:** `1000 × 760` unidades; grilla de ladrillos `14 × 10`.
- **Vidas:** 3 iniciales (máximo 9 con cápsulas `ExtraLife`).
- **Combos:** cada impacto destructible sin tocar la paleta incrementa `ComboCount`; multiplicador `min(8, 1 + ComboCount / 3)`. Tocar la paleta reinicia el combo.
- **Completar nivel:** destruir todos los ladrillos destructibles (`Indestructible` no bloquea). Bonus de `500 × LevelNumber`.

## Tipos de ladrillo
| Tipo | HP | Comportamiento | Código visual |
| --- | --- | --- | --- |
| `Standard` | 1 | Puntuación escalada por fila | Rectángulo biselado con brillo superior |
| `Armored` | 2–3 | Grietas progresivas al recibir daño | Borde metálico grueso + grietas + pips de HP |
| `Indestructible` | ∞ | Rebote metálico; inmune a bolas/láser | Acero con 4 remaches y barra diagonal |
| `Explosive` | 1 | Reacción en cadena 3×3 | Rombo/llama pulsante en el centro |
| `PowerBrick` | 1 | Suelta cápsula garantizada | Estrella giratoria de 8 puntas |

## Cápsulas (7)
- `M` **Multiball:** divide hasta 3 bolas simultáneas. Perder una no quita vida mientras quede otra.
- `L` **Laser:** cañones duales en la paleta (12 s, disparo con `Space` / clic).
- `C` **Catch:** imán que pega la bola a la paleta para apuntar el relanzamiento (15 s).
- `W` **Expand:** amplía la paleta de `128` a `196` unidades (15 s).
- `S` **Slow:** reduce la velocidad de las bolas activas a `295` u/s (12 s).
- `F` **Fireball:** bola perforante que atraviesa ladrillos destructibles sin rebotar (8 s).
- `E` **ExtraLife:** suma +1 vida (o +500 pts si ya está en el máximo).
