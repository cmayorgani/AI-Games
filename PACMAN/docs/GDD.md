# GDD — Pac-Man — Laberinto Arcade v1.0.0

## 1. Visión general
Reinterpretación fiel y accesible del clásico arcade de 1980 en formato `28×31`, enfatizando la legibilidad visual de la **inteligencia artificial auténtica de los cuatro fantasmas** mediante un overlay en vivo opcional.

## 2. Laberintos (4 mapas 28×31 verificados)
| ID | Nombre | Características |
|---|---|---|
| `classic` | Clásico 1980 | Simetría arcade tradicional con túnel central en fila 14. |
| `double-tunnel` | Doble Túnel | Dos túneles laterales (filas 7 y 14) para rutas de escape rápidas. |
| `central-vault` | Bóveda Central | Pasillos concéntricos cerrados que premian lectura anticipada. |
| `neon-stadium` | Estadio Neón | Carriles abiertos de alta velocidad con islas tácticas. |

Cada mapa garantiza exactamente 4 energizers (`O`), casa de fantasmas (`H`) con puerta (`-`), spawn válido (`P`), spawn de fruta (`F`), túnel(es) simétricos (`T`) y conectividad total verificada mediante BFS.

## 3. Reglas y puntuación
- **Bola normal:** `10 pts`
- **Energizer:** `50 pts` + modo *Frightened*
- **Combo de fantasmas asustados:** `200 → 400 → 800 → 1,600 pts`
- **Frutas bonus (tras 70 y 170 bolas):** Cereza (`100`), Fresa (`300`), Naranja (`500`), Manzana (`700`), Melón (`1,000`), Galaxian (`2,000`), Campana (`3,000`), Llave (`5,000`)
- **Vida extra:** `10,000 pts` (una vez por partida)
- **Vidas iniciales:** `3`

## 4. Inteligencia Artificial (1980)
- **Desempate:** `Up → Left → Down → Right`
- **Anti-reversión:** los fantasmas no pueden girar 180° en intersecciones normales; solo se revierten en transiciones globales `Scatter ↔ Chase` o al entrar en `Frightened`.
- **Blinky:** casilla exacta de Pac-Man; **Cruise Elroy** acelera y anula `Scatter` al quedar pocas bolas.
- **Pinky:** `4` casillas delante de la dirección de Pac-Man.
- **Inky:** pivote `2` casillas delante de Pac-Man; objetivo `2 * pivot - blinky`.
- **Clyde:** persigue si distancia euclidiana `> 8`, se retira a `(0, 30)` si `<= 8`.
- **Túneles:** penalización del `50%` de velocidad para fantasmas.
