# GDD — Sokoban: Maestro del Almacén (v1.0.0)

## Concepto
Juego de lógica y estrategia espacial en cuadrícula discreta donde el operario debe **empujar todas las cajas hacia las casillas meta** sin poder jalar ni empujar dos cajas simultáneamente.

## Estructura de campaña (100 niveles verificados)
| Capítulo | Rango | Dificultad | Cajas | Enfoque |
|---|---|---|---|---|
| Cap. 1 · Almacén Básico | `001–025` | 1–2 | 1–2 | Empuje básico, giros, primeras esquinas |
| Cap. 2 · Pasillos y Esquinas | `026–050` | 2–3 | 2–3 | Corredores estrechos y evitar esquinas muertas |
| Cap. 3 · Logística Avanzada | `051–075` | 3–4 | 3–4 | Apartar cajas temporalmente y cambio de lado |
| Cap. 4 · Maestro del Almacén | `076–100` | 4–5 | 4–5 | Coordinación de grupo y optimización de empujes |

Todos los niveles pasan verificación estructural (`IsStructurallyClosed`, `Boxes == Goals`, unicidad ASCII) y poseen una cadena `VerifiedSolution` (`U/D/L/R`) validada por `xUnit`.

## Puntuación por estrellas
- **1★:** nivel completado.
- **2★:** pasos `≤ ParMoves`.
- **3★:** empujes `≤ ParPushes` (máximo `300 ★` en la campaña).
