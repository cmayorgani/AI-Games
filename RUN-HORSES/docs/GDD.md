# GDD — Run Horse — Hipódromo Táctico (`v1.0.0`)

## 1. Visión general
**Run Horse** evoluciona de una carrera aleatoria simple en Electron a un simulador hípico nativo en **Godot 4.5 .NET**, conservando su garantía matemática de sorteo justo y añadiendo profundidad táctica opcional.

## 2. Plantilla de 12 caballos
| # | ID | Nombre | Color | Patrón de seda | Estilo base |
| --- | --- | --- | --- | --- | --- |
| 01 | `sol` | Sol de Oro | `#F59E0B` | Liso (`Solid`) | Punta |
| 02 | `brisa` | Brisa | `#34D399` | Franjas (`Stripes`) | Acecho |
| 03 | `trueno` | Trueno | `#38BDF8` | Galones (`Chevrons`) | Punta |
| 04 | `canela` | Canela | `#FB7185` | Rombos (`Diamonds`) | Remate |
| 05 | `luna` | Luna | `#C084FC` | Estrellas (`Stars`) | Remate |
| 06 | `cometa` | Cometa | `#22D3EE` | Aros (`Hoops`) | Acecho |
| 07 | `relampago` | Relámpago | `#FACC15` | Galones (`Chevrons`) | Punta |
| 08 | `estrella` | Estrella | `#F472B6` | Estrellas (`Stars`) | Acecho |
| 09 | `vientosur` | Viento Sur | `#4ADE80` | Franjas (`Stripes`) | Remate |
| 10 | `ambar` | Ámbar | `#FB923C` | Rombos (`Diamonds`) | Punta |
| 11 | `zafiro` | Zafiro | `#60A5FA` | Aros (`Hoops`) | Acecho |
| 12 | `sombra` | Sombra | `#94A3B8` | Liso (`Solid`) | Remate |

## 3. Modos de carrera
- **Sorteo Justo (CSPRNG):**
  - Mezcla Fisher-Yates de carriles y orden objetivo con `RandomNumberGenerator.GetInt32`.
  - Sin favoritos ocultos, sin bonificación por carril ni ventajas por caballo.
  - Oscilaciones suaves de ritmo en apertura/mitad para emoción visual, convergiendo al orden justo en recta final con márgenes positivos.
- **Grand Prix Táctico:**
  - `Punta`: salida veloz, mayor consumo temprano.
  - `Acecho`: ritmo equilibrado, ideal para aprovechar rebufo.
  - `Remate`: ahorro inicial y aceleración fuerte en el último 28%.
  - **Rebufo (drafting):** correr entre `0.8 m` y `20 m` detrás de otro competidor reduce el gasto de energía al `62%`.
  - **Agotamiento (`bonk`):** si la resistencia llega a `0`, la velocidad cae al `72%`.
  - **Sprint (`Espacio`):** impulso de `+24%` de velocidad a cambio de mayor consumo de resistencia.

## 4. Pistas, clima y distancias
- **Superficies:** `Césped` (rápida), `Sintética` (estable ante clima), `Arena` (mayor exigencia física).
- **Condición:** `Seco`, `Húmedo`, `Barro`.
- **Distancias:** `1000 m` (Velocidad), `1600 m` (Milla), `2400 m` (Clásico).

## 5. Torneos y Foto-Finish
- Formatos: Carrera única (`1`), Copa `3`, Copa `5`.
- Puntuación: `1°=10`, `2°=6`, `3°=4`, `4°=2`, `5°=1`, `6°+=0`.
- Multijugador local opcional de `1` a `6` jugadores con nombre propio y caballo elegido.
- Foto-Finish registra tiempos oficiales en milisegundos, ventaja en cuerpos (`1 cuerpo ≈ 2.4 m`) e instantáneas interpoladas para replay `0.5x`.
