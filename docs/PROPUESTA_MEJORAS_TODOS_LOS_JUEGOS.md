# Propuesta Integral de Mejoras — AI-Games (22 Juegos + Hub)

> Documento actualizado tras completar las **Fases 1–3** del catálogo **AI-Games** (fecha: **2 de enero de 2027**). Todos los **23 proyectos** cuentan con `LICENSE` **GNU GPL-3.0**, CI de pruebas `dotnet test` ([`.github/workflows/ci-tests.yml`](../.github/workflows/ci-tests.yml)), **Godot 4.5 .NET**, **C# / .NET 8**, **xUnit**, instaladores **Linux (`.deb`)** + **Windows (`.zip` / Inno Setup `.iss`)**, zoom global **`100%–200%`**, 3 paletas incluyendo **Alto Contraste**, audio procedural y ayuda **`F1`**.

## 0. Estado completado en esta ronda (Fases 1–3)

- **Transversales (`T-1`, `T-5`, `T-6`):** ✅ `LICENSE` GNU GPL-3.0 unificado en los 23 proyectos; ✅ CI `.github/workflows/ci-tests.yml` para las 23 soluciones `.sln`; ✅ Fix GLES3 `_render_batch` en `F1/TrackCanvas.cs`.
- **AI-Games Hub (`H-1`, `H-2`, `H-4`, `H-5`):** ✅ `★ Favoritos`, franja `Recientes`, botón `Aplicar accesibilidad`, modal `i` de notas/detalles (`21/21` tests).
- **Salto gráfico 2.5D completado en los 5 juegos restantes + mejoras:** ✅ `Bubble Shot` (*Bomb/Rainbow*, `31/31`), ✅ `BrickBreaker` (*Boss Brick* niveles `5/10/15/20`, `27/27`), ✅ `Pac-Man` (*Turbo `1.25×`*, *Scatter/Chase*, `38/38`), ✅ `Pong` (*Air Hockey* + Torneo 4 rivales, `27/27`), ✅ `Run Horse` (hipódromo/galope multifase + estado de pista, `20/20`).
- **Profundidad en Simuladores, Carreras y Estrategia:** ✅ `F1` (`Q1/Q2/Q3`, *Safety Car/VSC*, límites de pista `+5 s`, coche fantasma, `67/67`), ✅ `ATC` (`MAYDAY`, viento cambiante, tráfico pico/valle, `81/81`), ✅ `Submarine` (`Kilo`/`Virginia`, daños/reparación, helicóptero ASW, `36/36`), ✅ `Eagle Lander` (Apollo 11–17 + gráfica telemetría, `21/21`), ✅ `Dune 2000` (`Ctrl+1..9`, rally points, escaramuza 3 Casas, `35/35`), ✅ `Flight Sim 3D` (IFR multipunto, tráfico IA, replay 12 s, `31/31`), ✅ `Scorched Tanks` (memoria de disparo IA + búnkeres destructibles, `25/25`).
- **Siguiente horizonte (backlog futuro):** `T-2` (remapeo completo/gamepad global), `T-3` (logros globales), `T-4` (`AiGames.Common`), editores visuales (`RAIL-DISPATCH`, `DUNE-2000`, `BRICKBREAKER`), rampas/4ª mesa en `PINBALL`, agua/lava en `SCORCHED-TANKS`, M&A/modo histórico en `SKYLINE CEO`, hangar/LSO 3D en `CARRIER-OPS`.

---

## 1. Resumen ejecutivo del catálogo

- **Total actual:** **22 juegos jugables + AI-Games Hub** (**23 proyectos Godot 4.5 .NET**).
- **Código fuente auditado:** **> 132 700 líneas de C#** (~365 archivos `.cs` sin `bin/` ni `obj/`).
- **Cobertura de pruebas:** > 550 atributos `[Fact]` / `[Theory]` en xUnit en todo el repositorio (con Carrier Ops y Skyline CEO ampliándose actualmente).
- **Distribución por categoría:**
  - **Simulación y Estrategia (8):** `ATC`, `Submarine`, `Eagle Lander`, `Skyline CEO`, `Carrier Ops`, `Dune 2000`, `Rail Control` (#20), `Skyline Flight 3D` (#22).
  - **Carreras (2):** `F1`, `Run Horse`.
  - **Puzzle (3):** `Tetris`, `Sokoban`, `Bubble Shot`.
  - **Arcade (9):** `BrickBreaker`, `Paratrooper`, `Asteroides`, `Centipede`, `Pac-Man`, `Pinball`, `Pong`, `Robots Wars`, `Scorched Tanks` (#21).

### Estado base auditado

| Proyecto | Archivos `.cs` | Líneas C# | Atributos xUnit | `README` / `CREDITS` | Licencia detectada |
|---|---:|---:|---:|---|---|
| `AI-GAMES-HUB` | 7 | 829 | 9 | OK / OK | GPL-3.0 |
| `AIRLINE-TYCOON` | 15 | 6 991 | 35* | OK / OK | GPL-3.0 |
| `ASTEROIDES` | 13 | 4 271 | 17 | OK / OK | `CHECK` (verificar cabecera/README) |
| `ATC` | 39 | 10 183 | 69 | OK / OK | `CHECK` (verificar cabecera/README) |
| `BRICKBREAKER` | 12 | 4 219 | 23 | OK / OK | `CHECK` (verificar cabecera/README) |
| `BUBBLE-SHOT` | 13 | 4 776 | 27 | OK / OK | `CHECK` (verificar cabecera/README) |
| `CARRIER-OPS` | 15 | 7 428 | 36* | OK / OK | GPL-3.0 |
| `CENTIPEDE` | 11 | 4 618 | 17 | OK / OK | `CHECK` (verificar cabecera/README) |
| `DUNE-2000` | 16 | 11 207 | 32 | OK / OK | GPL-3.0 |
| `EAGLE-LANDER` | 13 | 3 908 | 16 | OK / OK | `CHECK` (verificar cabecera/README) |
| `F1` | 25 | 11 036 | 52 | OK / OK | GPL-3.0 |
| `FLIGHT-SIM` | 14 | 5 470 | 24 | OK / OK | GPL-3.0 |
| `PACMAN` | 14 | 4 555 | 24 | OK / OK | GPL-3.0 |
| `PARATROOPER` | 12 | 4 655 | 28 | OK / OK | GPL-3.0 |
| `PINBALL` | 15 | 5 384 | 25 | OK / OK | `CHECK` (verificar cabecera/README) |
| `PONG` | 11 | 3 247 | 22 | OK / OK | `CHECK` (verificar cabecera/README) |
| `RAIL-DISPATCH` | 12 | 6 475 | 23 | OK / OK | GPL-3.0 |
| `ROBOTS-WARS` | 14 | 5 626 | 18 | OK / OK | `CHECK` (verificar cabecera/README) |
| `RUN-HORSES` | 15 | 4 566 | 16 | OK / OK | `CHECK` (verificar cabecera/README) |
| `SCORCHED-TANKS` | 14 | 5 617 | 22 | OK / OK | GPL-3.0 |
| `SOKOBAN` | 19 | 7 528 | 23 | OK / OK | `CHECK` (verificar cabecera/README) |
| `SUBMARINE` | 15 | 6 229 | 28 | OK / OK | GPL-3.0 |
| `TETRIS` | 11 | 3 899 | 24 | OK / OK | GPL-3.0 |

*\*`AIRLINE-TYCOON` y `CARRIER-OPS` tienen sus paquetes de mejoras de jugabilidad (`A-1..A-5` y `C-1..C-4`) actualmente en ejecución.*

---

## 2. Bloque 0 — Mejoras Transversales (los 23 proyectos)

| ID | Mejora | Alcance | Esfuerzo | Impacto |
|---|---|---|---|---|
| **T-1** | **Homogeneización GPL-3.0** | Añadir/confirmar `LICENSE` y mención explícita `GNU GPL-3.0` en los 11 proyectos marcados `CHECK`: `ASTEROIDES`, `ATC`, `BRICKBREAKER`, `BUBBLE-SHOT`, `CENTIPEDE`, `EAGLE-LANDER`, `PINBALL`, `PONG`, `ROBOTS-WARS`, `RUN-HORSES` y `SOKOBAN`. | S | Alto |
| **T-2** | **Soporte unificado de mando (gamepad) y remapeo de teclas** | Persistir controles y ejes analógicos en `UserSettings` para todos los juegos Arcade, Carreras y Simulación (manteniendo accesibilidad sin ratón). | M | Alto |
| **T-3** | **Logros, medallas y estadísticas globales** | Archivo ligero JSON por juego leído por `AI-GAMES-HUB` para mostrar horas jugadas, récords, niveles/misiones completadas y medallas. | M | Alto |
| **T-4** | **Librería común opcional `AiGames.Common`** | Compartir helpers de partículas, `AudioStreamGenerator`, tema de alto contraste, control de zoom y serialización segura sin duplicar código. | L | Medio |
| **T-5** | **Workflow CI de pruebas y smoke tests** | Añadir `.github/workflows/ci-tests.yml` que ejecute `dotnet test` + humo headless `--quit-after 30` en cada PR/push (separado de `release-ai-games.yml`). | S | Alto |
| **T-6** | **Corrección menor GLES3 en F1** | Investigar y eliminar el aviso `Parameter "pb" is null. at: _render_batch` observado en Mesa Intel HD 4000 durante partidas de `F1`. | S | Medio |

---

## 3. Bloque 1 — Simulación y Estrategia (8 juegos)

| # | Juego | Estado actual clave | Próximas mejoras recomendadas | Esfuerzo |
|---|---|---|---|---|
| 1 | **ATC** | Radar PPI, 13 aeropuertos reales, VOR/ILS, handoffs `CON/HO`, consola texto, `69` tests | • Tráfico realista por **franjas horarias** (horas pico y valles).<br>• Emergencias **`MAYDAY`** con prioridad (fallo motor, mínimo combustible, médica).<br>• **Viento cambiante** con transición de pista activa.<br>• Voz sintética TTS/radio opcional y **repetición de incidentes**. | M |
| 2 | **Submarine** | 4 clases, 5 teatros, termoclina, baffles, periscopio con siluetas navales y cascada LOFAR continua | • **Campaña dinámica** de patrullas con reabastecimiento en puerto.<br>• **Helicópteros ASW** con sonar sumergido y sonoboyas.<br>• Gestión de **daños por compartimento**, inundación y tripulación.<br>• 2 clases nuevas (*Kilo* diésel-eléctrico y *Virginia* SSN). | L |
| 3 | **Eagle Lander** | 5 cuerpos celestes, consola DSKY Apollo, alarmas 1201/1202 | • Modo **Órbita → Descenso completo** (inyección orbital lunar).<br>• Gestión de **RCS, temperatura y paneles solares**.<br>• Misiones históricas **Apollo 11–17** con orografía real de cada sitio.<br>• Repetición de telemetría y perfil de descenso. | M |
| 4 | **Skyline CEO** *(Aerolíneas)* | En curso `A-1..A-5`: slots, cabinas, nivel de servicio, calendario estacional, puntualidad, alianzas *codeshare*, optimizador de tarifas, alertas en mapa, 12+ eventos y 9 escenarios | • **Fusiones y adquisiciones (M&A)** de aerolíneas rivales.<br>• **Vuelos multi-escala** y conexiones de red con tiempos de escala.<br>• **Tripulaciones y sindicatos** (salarios, fatiga, huelgas).<br>• **Modo histórico 1978–2026** (desregulación, 2001, 2008, pandemia). | L |
| 5 | **Carrier Ops** *(Portaaviones)* | Barco 2.5D renovado + en curso `C-1..C-4`: LSO interactivo, catapultas clicables, cable en V, rearme, interceptación CAP, SAM en vuelo y cargas | • Vista **3D opcional del aterrizaje LSO** (reutilizando `FlightWorld3D`).<br>• Gestión del **hangar inferior** (reparaciones, elevadores, colas).<br>• **Guerra electrónica detallada** (chaff/flares, jamming EW direccional).<br>• **Grupo de combate multi-buque** controlable (escoltas AEGIS). | L |
| 6 | **Dune 2000** | 20 mapas grandes, sprites 2.5D, pathfinding A*, sidebar Westwood con radar radial y balanceo fiel a 1998 | • **Grupos de control `Ctrl+1..9`** y puntos de reunión (*rally points*) por fábrica.<br>• **Niebla de guerra** con oscurecimiento dinámico de áreas exploradas.<br>• Escaramuzas de **3–4 Casas simultáneas** y alianzas.<br>• **Editor de mapas** exportable a JSON. | M |
| 7 | **Rail Control** (`RAIL-DISPATCH` #20) | 8 redes + Infinito, trenes articulados, puentes/túneles, agujas, señales ABS y mejoras | • **Editor visual de redes** ferroviarias (vías, estaciones, puentes).<br>• Horarios con **trenes especiales** y averías temporales en vía.<br>• **Electrificación de líneas** (pantógrafos y subestaciones).<br>• **Clima dinámico** (nieve/hojas reduciendo capacidad de frenado).<br>• Cooperativo local / desafío diario por semilla. | M |
| 8 | **Skyline Flight 3D** (`FLIGHT-SIM` #22) | 3D 6-DOF, 4 aviones, 6 regiones, PFD/HUD/ND/ILS/PAPI/AP, Escuela (6 lecciones) y 5 desafíos | • **Planificador de vuelo IFR multipunto** con radioayudas VOR/NDB encadenadas.<br>• **Cabina 3D interactiva** con instrumentos vivos en panel 3D.<br>• **Tráfico aéreo IA** en circuitos alrededor de aeropuertos.<br>• **Repetición instantánea de aterrizaje** (cámara torre/pista).<br>• Misiones de **rescate y extinción de incendios**. | L |

---

## 4. Bloque 2 — Carreras (2 juegos)

| # | Juego | Estado actual clave | Próximas mejoras recomendadas | Esfuerzo |
|---|---|---|---|---|
| 9 | **F1** | 24 circuitos, 10 escuderías, modo 2D Racing UR2D, pit stops, ERS/DRS, lluvia | • **Clasificación completa Q1/Q2/Q3** con eliminación de 5 pilotos.<br>• **Safety Car / VSC físico** con agrupación real de la IA.<br>• **Comisarios y sanciones** (límites de pista, 5 s, *drive-through*).<br>• **Set-up** de alerón y reparto de frenos.<br>• **Repetición de mejor vuelta con fantasma (*ghost*)**. | L |
| 10 | **Run Horse** | 12 caballos de pelajes distintos, Sorteo Justo CSPRNG, Grand Prix Táctico, Foto-Finish | • **Mejora gráfica 2.5D del hipódromo:** gradas con público, vallas, polvo/barro según lluvia/seco.<br>• **Animación de galope por fases** más fluida para cada caballo.<br>• **Modo Liga / Temporada** con entrenamiento, lesiones leves y genealogía/estadísticas históricas. | M |

---

## 5. Bloque 3 — Puzzle (3 juegos)

| # | Juego | Estado actual clave | Próximas mejoras recomendadas | Esfuerzo |
|---|---|---|---|---|
| 11 | **Tetris** | SRS oficial, 7-Bag, Hold, Ghost, T-Spin, giro 180°, Versus 2P local | • **40-Lines** con fantasma de récord personal.<br>• Modo ***Cheese Race*** (limpieza de basura por velocidad).<br>• **Temas sonoros y visuales desbloqueables**.<br>• **Repetición / exportación** de mejores jugadas T-Spin. | M |
| 12 | **Sokoban** | Atlas 2.5D `ImageTexture`, 100 niveles, deadlocks, BFS, Editor `.xsb`, Replay | • **Solución paso a paso** con animación suave de cámara.<br>• **Clasificación por medallas** (óptimo de pasos y empujes).<br>• **Packs temáticos comunitarios** importables desde carpeta `.xsb`.<br>• **Deshacer multi-paso visual** en línea de tiempo. | M |
| 13 | **Bubble Shot** | 20 puzzles + Infinito, bank shots, swap, avalanchas, Versus 2P local | • **Mejora gráfica 2.5D:** burbujas translúcidas con refracción/brillo y fondo temático por mundo.<br>• **Burbujas especiales:** bomba, arcoíris, hielo y piedra.<br>• **Modo Aventura de 50 niveles** con jefes.<br>• **Trayectoria asistida configurable** (sin ayuda / 1 rebote / completa). | M |

---

## 6. Bloque 4 — Arcade (9 juegos)

| # | Juego | Estado actual clave | Próximas mejoras recomendadas | Esfuerzo |
|---|---|---|---|---|
| 14 | **BrickBreaker** | 20 niveles, rebote ±65° *English*, 5 ladrillos, 7 cápsulas | • **Mejora gráfica 2.5D:** ladrillos biselados metálicos/cristal con partículas de fractura y estela luminosa.<br>• **Batallas de jefe** cada 5 niveles.<br>• **Editor de niveles propios** y **modo 2P cooperativo/versus**. | M |
| 15 | **Paratrooper** | Horizonte/ciudad/nubes/reflectores, aeronaves 2.5D, paracaídas con balanceo, FX | • **Biomas de defensa:** desierto, ártico y cubierta de portaaviones.<br>• **Helicópteros artillados y jefe bombardero pesado**.<br>• **Tienda de mejoras** entre oleadas en modo Táctico. | M |
| 16 | **Asteroides** | Física 0G, nebulosa `ImageTexture`, 3 capas de paralaje, cráteres rotatorios | • **OVNIs clásicos** (chico/grande) con disparo predictivo.<br>• **Campos de gravedad / agujeros negros** en oleadas avanzadas.<br>• **Hiperespacio de emergencia** y **modo 2P cooperativo**. | M |
| 17 | **Centipede** | Suelo orgánico `ImageTexture`, hongos curvos, ciempiés brillante, araña/pulga/escorpión | • **Progresión de estaciones/biomas** cada 3 oleadas.<br>• **Armas temporales** (disparo doble / veneno anti-hongos).<br>• **Modo 2P cooperativo** y tabla de récords arcade con iniciales. | S |
| 18 | **Pac-Man** | 4 laberintos `28×31`, IA auténtica de los 4 fantasmas | • **Mejora gráfica 2.5D:** neón volumétrico, laberintos temáticos y **animaciones de intermedio** (*intermissions*).<br>• **Modo *Ms. Pac-Man*** (frutas móviles y túneles dobles).<br>• **Modo turbo** y visualización didáctica de tiempos *Scatter/Chase*. | M |
| 19 | **Pinball** | Física corregida en flippers/inlanes (240 Hz), 3 mesas `ImageTexture`, LEDs, chispas | • **Rampas elevadas multinivel** con rieles de alambre (*wireforms*).<br>• **4ª mesa temática** (*Aventura Pirata / Volcán*).<br>• **Misiones encadenadas con *Wizard Mode*** y récords persistentes por mesa. | L |
| 20 | **Pong** | 1P vs IA (4 niveles), 2P local, *spin*, 4 modificadores arcade | • **Mejora gráfica 2.5D tipo mesa de aire (*Air Hockey / Neon Synth*)** con estela dinámica.<br>• **Torneo arcade** contra 6 rivales IA con habilidades únicas.<br>• **Modo 2v2 dobles**. | S |
| 21 | **Robots Wars** | Suelo metálico `ImageTexture`, muros 2.5D, grietas incandescentes, arcos eléctricos, mechs/jefe | • **Campaña por sectores** con árbol de mejoras del chasis (escudo, cadencia, drones aliados).<br>• **Modo 2P cooperativo local**.<br>• **Generador de arenas** con trampas láser. | M |
| 22 | **Scorched Tanks** (`SCORCHED-TANKS` #21) | Terreno destructible `960×540`, 8 biomas, 12 armas/utilidades, tienda, IA y Hotseat 2–4P | • **Físicas de agua/lava** acumulándose y fluyendo en cráteres.<br>• **Viento dinámico por capas de altitud**.<br>• **Edificios y búnkeres destructibles** sobre el terreno.<br>• **IA con memoria de disparos previos** (ajuste fino turno a turno) y **torneo de liga persistente**. | M |

---

## 7. Bloque 5 — AI-Games Hub

| ID | Mejora | Beneficio | Esfuerzo |
|---|---|---|---|
| **H-1** | **Progreso global y últimos jugados** | Sección superior con acceso rápido a los últimos 4 juegos abiertos y resumen de logros/campañas. | M |
| **H-2** | **Favoritos y etiquetas personalizadas** | Filtrar por *Favoritos*, *Multijugador 2P*, *Con Campaña* o *3D*. | S |
| **H-3** | **Miniaturas animadas al pasar el ratón** | Previsualización visual más viva en cada tarjeta del Hub. | M |
| **H-4** | **Perfil global de accesibilidad** | Propagar zoom `100%–200%`, paleta de Alto Contraste, Movimiento Reducido y silencio a todos los juegos desde un solo lugar. | M |
| **H-5** | **Notas de versión y lanzador de actualizaciones** | Mostrar qué cambió en cada juego y verificar si existe un build local más reciente. | S |

---

## 8. Hoja de ruta priorizada en 4 Fases

```mermaid
flowchart LR
  F1["Fase 1: Base y Licencias (S)"] --> F2["Fase 2: Pulido Gráfico 2.5D Restante (M)"]
  F2 --> F3["Fase 3: Profundidad de Simuladores y Carreras (L)"]
  F3 --> F4["Fase 4: Logros, Hub, Editores y 2P (M/L)"]
```

| Fase | Entregables principales | Impacto | Esfuerzo |
|---|---|---|---|
| **Fase 1 — Base, Licencias y CI** | `T-1` (11 proyectos a GPL-3.0), `T-5` (workflow CI tests + humo), `T-6` (fix GLES3 `F1`), `H-2` (favoritos/filtros Hub). | Muy alto | S |
| **Fase 2 — Salto Gráfico 2.5D Restante** | Overhauls visuales pendientes: `Bubble Shot`, `BrickBreaker`, `Pac-Man`, `Pong`, `Run Horse` + `T-2` (gamepad/remapeo base). | Muy alto | M |
| **Fase 3 — Profundidad en Simuladores** | `F1` (Q1–Q3, Safety Car, sanciones), `ATC` (`MAYDAY`, horas pico, cambio pista), `FLIGHT-SIM` (IFR multipunto, tráfico IA, replay), `Submarine` (campaña/ASW/daños), `Dune 2000` (grupos `Ctrl+1..9`, rally, 3–4 Casas), `Carrier Ops` (hangar/LSO 3D opcional), `Skyline CEO` (M&A/histórico). | Muy alto | L |
| **Fase 4 — Comunidad, Editores y Hub** | `T-3` (logros globales), `H-1/H-3/H-4` (Hub conectado), editores (`RAIL-DISPATCH`, `DUNE-2000`, `BRICKBREAKER`), `SCORCHED-TANKS` (agua/lava/búnkeres), `PINBALL` (rampas/4ª mesa) y `T-4` (`AiGames.Common`). | Alto | M–L |

## 9. Criterios de verificación por entrega

Cada mejora que se implemente en cualquiera de las fases deberá cumplir el estándar de la serie:
1. Pruebas unitarias `dotnet test -c Release` en verde (`0` fallos) con tests nuevos para cada mecánica añadida.
2. Compilación y empaquetado `./scripts/build.sh all` (`0` advertencias, `0` errores, `.deb` y `.zip` actualizados).
3. Smoke test headless `godot-mono --headless --quit-after 30` con salida `0` y sin errores de script/escena.
4. Sin binarios compilados en Git (`.deb`, `.zip`, `.dll`, `.exe`, `.x86_64`, `.pck`, `.so`).
