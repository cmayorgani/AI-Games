# GDD — ROBOTS-WARS: Arena Táctica (v1.0.0)

## Concepto

Arena cenital retro-futurista donde un mech táctico debe sobrevivir a oleadas en salas conectadas de `25×17` con 4 salidas anchas de 5 celdas. Cada sala exige lectura espacial, uso de cobertura destructible, gestión de calor y respuesta a telegrafías hostiles.

## Modos de reglas

| Modo | Casco | Escudo | Dash (`Shift`) | Calor de arma | Compuertas |
| --- | --- | --- | --- | --- | --- |
| **Táctico** | 3 HP | 1 impacto, recarga 6 s | Sí (cooldown 2 s + invulnerabilidad breve) | Sí (sobrecalentamiento y enfriamiento) | Bloqueadas hasta despejar la sala |
| **Clásico Arcade** | 1 HP | No | No | No | Abiertas desde el inicio |

## Ritmo de combate (`PaceMode`)

- **Deliberado (`0.72×`)**: permite reacción metódica y aprendizaje.
- **Normal (`1.0×`)**: velocidad equilibrada estándar.
- **Intenso (`1.35×`)**: combate acelerado de alta presión.

## Clases hostiles

| Clase | Rol táctico | Rasgo distintivo |
| --- | --- | --- |
| `Scout` | Hostigamiento rápido | Alta velocidad, 1 HP, silueta en flecha |
| `Trooper` | Infantería media | Movimiento BFS, 2 HP, mech articulado |
| `Heavy` | Supresión de área | Lento, 4 HP, ráfaga de 3 proyectiles, orugas |
| `Sniper` | Amenaza de precisión | **Láser punteado de aviso durante 1.2 s** antes de disparar |
| `EmpDrone` | Riesgo/recompensa | Al destruirse libera un pulso EMP que aturde enemigos cercanos |
| `SectorBoss` | Jefe (cada 5 salas) | 18 HP, torretas orbitales destructibles (6 HP), andanadas múltiples |

## Armamento y recogibles

- **Plasma (`1`)**: munición infinita, bajo calor.
- **Láser Perforante (`2`)**: atraviesa múltiples objetivos en línea recta.
- **Dispersión (`3`)**: abanico de 5 proyectiles de corto/medio alcance.
- **Pulso EMP (`4`)**: onda expansiva que elimina proyectiles enemigos cercanos y aturde hostiles.
- **Reparación**: restaura +1 de casco en modo Táctico.

## Informe de misión (AAR)

Al finalizar la partida se genera `SessionSummary` con salas despejadas/visitadas, puntuación, bajas por clase, disparos, impactos, precisión (%), bloqueos de escudo, impulsos usados, pulsos EMP, jefes derrotados, tiempo transcurrido y causa de fin.
