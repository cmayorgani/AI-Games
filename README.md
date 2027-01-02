# AI-Games — Serie v1.0.0

Colección de **23 juegos de escritorio** + **AI-Games Hub** estandarizados en versión **1.0.0** sobre **Godot 4.5 .NET**, **C# / .NET 8** y **xUnit**, con instaladores nativos para **Linux (`.deb`)** y **Windows 11 (`.zip` / Inno Setup `.exe`)**, accesibilidad para baja visión (zoom global `100%–200%`, 3 paletas incluyendo alto contraste), audio procedural y guía integrada (`F1`).

## Lanzador Gráfico

- **[AI-Games Hub](AI-GAMES-HUB/README.md)** (`1.0.0`) — Lanzador de escritorio con filtros, búsqueda e iconos SVG para los 23 juegos (`./AI-GAMES-HUB/scripts/build.sh all`).

## Juegos incluidos (23)

| Juego | Versión | Contenido destacado | Compilar / Probar | Instaladores | Créditos |
|---|---|---|---|---|---|
| **[ATC](ATC/README.md)** | `1.0.0` | Radar militar PPI, 13 aeropuertos reales, VOR/ILS, handoffs `CON/HO`, autocompletado `Tab`, consola texto | `./ATC/scripts/build.sh all` | `atc_1.0.0_amd64.deb` · `ATC-Windows-1.0.0-x64.zip` | [CREDITS](ATC/CREDITS.md) |
| **[Carrier Ops](CARRIER-OPS/README.md)** | `1.0.0` | Portaaviones: Cubierta, Radar CATCC, LSO La Bola, CIC, 5 portaaviones, 13 aeronaves, campaña | `./CARRIER-OPS/scripts/build.sh all` | `carrier-ops_1.0.0_amd64.deb` · `CarrierOps-Windows-1.0.0-x64.zip` | [CREDITS](CARRIER-OPS/CREDITS.md) |
| **[Dune 2000](DUNE-2000/README.md)** | `1.0.0` | RTS clásico: Atreides/Harkonnen/Ordos, 20 mapas grandes (`80×60`–`104×76`), losas, Carryalls, gusano Shai-Hulud y campaña | `./DUNE-2000/scripts/build.sh all` | `dune-2000_1.0.0_amd64.deb` · `Dune2000-Windows-1.0.0-x64.zip` | [CREDITS](DUNE-2000/CREDITS.md) |
| **[Rail Control](RAIL-DISPATCH/README.md)** | `1.0.0` | Despacho ferroviario: 8 redes + Infinito, trenes articulados, puentes/túneles, agujas, señales ABS y mejoras | `./RAIL-DISPATCH/scripts/build.sh all` | `rail-dispatch_1.0.0_amd64.deb` · `RailDispatch-Windows-1.0.0-x64.zip` | [CREDITS](RAIL-DISPATCH/CREDITS.md) |
| **[Scorched Tanks](SCORCHED-TANKS/README.md)** | `1.0.0` | Artillería balística: terreno destructible píxel a píxel, 8 biomas, 12 armas/utilidades, tienda, IA y Hotseat 2-4P | `./SCORCHED-TANKS/scripts/build.sh all` | `scorched-tanks_1.0.0_amd64.deb` · `ScorchedTanks-Windows-1.0.0-x64.zip` | [CREDITS](SCORCHED-TANKS/CREDITS.md) |
| **[Skyline Flight](FLIGHT-SIM/README.md)** | `1.0.0` | Simulador de vuelo 3D 6-DOF: 4 aviones, 6 regiones, PFD/HUD/ND/ILS/PAPI/AP, Escuela (6 lecciones) y 5 desafíos | `./FLIGHT-SIM/scripts/build.sh all` | `flight-sim_1.0.0_amd64.deb` · `FlightSim-Windows-1.0.0-x64.zip` | [CREDITS](FLIGHT-SIM/CREDITS.md) |
| **[Mini Metro+](MINI-METRO/README.md)** | `1.0.0` | Red de metro minimalista: **20 ciudades mundiales**, enrutamiento BFS con transbordos, Shinkansen, trazado octilineal, `Undo`, 4 modos y audio pentatónico | `./MINI-METRO/scripts/build.sh all` | `mini-metro_1.0.0_amd64.deb` · `MiniMetro-Windows-1.0.0-x64.zip` | [CREDITS](MINI-METRO/CREDITS.md) |
| **[Skyline CEO](AIRLINE-TYCOON/README.md)** | `1.0.0` | Gestión global de aerolíneas: 50 aeropuertos, 14 modelos, leasing, Jet-A1 hedge, 4 rivales IA, guardado JSON | `./AIRLINE-TYCOON/scripts/build.sh all` | `airline-tycoon_1.0.0_amd64.deb` · `AirlineTycoon-Windows-1.0.0-x64.zip` | [CREDITS](AIRLINE-TYCOON/CREDITS.md) |
| **[ASTEROIDES](ASTEROIDES/README.md)** | `1.0.0` | Física real 0G, 4 direcciones + `Espacio`, fragmentación multi-tamaño, oleadas | `./ASTEROIDES/scripts/build.sh all` | `asteroides_1.0.0_amd64.deb` · `Asteroides-Windows-1.0.0-x64.zip` | [CREDITS](ASTEROIDES/CREDITS.md) |
| **[BrickBreaker](BRICKBREAKER/README.md)** | `1.0.0` | 20 niveles, rebote ±65° + *English*, 5 tipos de ladrillo, 7 cápsulas (`M/L/C/W/S/F/E`) | `./BRICKBREAKER/scripts/build.sh all` | `brickbreaker_1.0.0_amd64.deb` · `BrickBreaker-Windows-1.0.0-x64.zip` | [CREDITS](BRICKBREAKER/CREDITS.md) |
| **[Bubble Shot](BUBBLE-SHOT/README.md)** | `1.0.0` | 20 puzzles + Infinito, swap burbujas, avalanchas y **Versus 2P local** | `./BUBBLE-SHOT/scripts/build.sh all` | `bubble-shot_1.0.0_amd64.deb` · `BubbleShot-Windows-1.0.0-x64.zip` | [CREDITS](BUBBLE-SHOT/CREDITS.md) |
| **[Centipede](CENTIPEDE/README.md)** | `1.0.0` | Ciempiés con división auténtica, hongos 4 HP/veneno, araña, pulga, escorpión | `./CENTIPEDE/scripts/build.sh all` | `centipede_1.0.0_amd64.deb` · `Centipede-Windows-1.0.0-x64.zip` | [CREDITS](CENTIPEDE/CREDITS.md) |
| **[Eagle Lander](EAGLE-LANDER/README.md)** | `1.0.0` | 5 cuerpos celestes, consola DSKY Apollo, alarmas 1201/1202, arco balístico | `./EAGLE-LANDER/scripts/build.sh all` | `eagle-lander_1.0.0_amd64.deb` · `EagleLander-Windows-1.0.0-x64.zip` | [CREDITS](EAGLE-LANDER/CREDITS.md) |
| **[F1](F1/README.md)** | `1.0.0` | 24 circuitos reales, Campeonato 24 GP, neumáticos/lluvia, Pit Stops, modo **2D Racing** y 2P | `./F1/scripts/build.sh all` | `f1_1.0.0_amd64.deb` · `F1-Windows-1.0.0-x64.zip` | [CREDITS](F1/CREDITS.md) |
| **[Pac-Man](PACMAN/README.md)** | `1.0.0` | 4 laberintos `28×31`, IA auténtica Blinky/Pinky/Inky/Clyde + overlay de objetivos | `./PACMAN/scripts/build.sh all` | `pacman_1.0.0_amd64.deb` · `PacMan-Windows-1.0.0-x64.zip` | [CREDITS](PACMAN/CREDITS.md) |
| **[Paratrooper](PARATROOPER/README.md)** | `1.0.0` | Modos Clásico 1982 y Táctico, helicópteros, pirámide de 4, cazas, bombas y power-ups | `./PARATROOPER/scripts/build.sh all` | `paratrooper_1.0.0_amd64.deb` · `Paratrooper-Windows-1.0.0-x64.zip` | [CREDITS](PARATROOPER/CREDITS.md) |
| **[Pinball](PINBALL/README.md)** | `1.0.0` | Física 240 Hz, **3 mesas temáticas**, Multiball, **Kickback**, Drop Targets, DMD, Tilt | `./PINBALL/scripts/build.sh all` | `pinball_1.0.0_amd64.deb` · `Pinball-Windows-1.0.0-x64.zip` | [CREDITS](PINBALL/CREDITS.md) |
| **[Pong](PONG/README.md)** | `1.0.0` | 1P vs IA (4 niveles) y 2P local, efecto *spin*, 4 modificadores arcade (`Bumpers/Multibola/Encoger/Portal`) | `./PONG/scripts/build.sh all` | `pong_1.0.0_amd64.deb` · `Pong-Windows-1.0.0-x64.zip` | [CREDITS](PONG/CREDITS.md) |
| **[ROBOTS-WARS](ROBOTS-WARS/README.md)** | `1.0.0` | 5 clases IA + jefes, línea de visión, barreras destructibles, modo Táctico/Clásico | `./ROBOTS-WARS/scripts/build.sh all` | `robots-wars_1.0.0_amd64.deb` · `RobotsWars-Windows-1.0.0-x64.zip` | [CREDITS](ROBOTS-WARS/CREDITS.md) |
| **[Run Horse](RUN-HORSES/README.md)** | `1.0.0` | 12 caballos de pelajes distintos, `SorteoJusto` CSPRNG + `GrandPrixTactico`, Foto-Finish | `./RUN-HORSES/scripts/build.sh all` | `run-horse_1.0.0_amd64.deb` · `RunHorse-Windows-1.0.0-x64.zip` | [CREDITS](RUN-HORSES/CREDITS.md) |
| **[Sokoban](SOKOBAN/README.md)** | `1.0.0` | 100 niveles, deadlocks, Click-to-Move BFS, **Editor `.xsb` + solver BFS** y **Replay** | `./SOKOBAN/scripts/build.sh all` | `sokoban_1.0.0_amd64.deb` · `Sokoban-Windows-1.0.0-x64.zip` | [CREDITS](SOKOBAN/CREDITS.md) |
| **[Submarine](SUBMARINE/README.md)** | `1.0.0` | 4 clases (WWII/Moderno), 5 teatros, termoclina, TMA, **LOFAR**, **periscopio giratorio** y torpedos | `./SUBMARINE/scripts/build.sh all` | `submarine_1.0.0_amd64.deb` · `Submarine-Windows-1.0.0-x64.zip` | [CREDITS](SUBMARINE/CREDITS.md) |
| **[Tetris](TETRIS/README.md)** | `1.0.0` | SRS, 7-Bag, Hold, T-Spin, giro 180°, PPS/APM, Maratón/Sprint/Ultra y **Versus 2P local** | `./TETRIS/scripts/build.sh all` | `tetris_1.0.0_amd64.deb` · `Tetris-Windows-1.0.0-x64.zip` | [CREDITS](TETRIS/CREDITS.md) |

## Estándar común de accesibilidad e interfaz

- **Zoom global de pantalla (`100%–200%`):** botones `A- / Zoom % / A+` y atajos `Ctrl++ / Ctrl+- / Ctrl+0` con persistencia local (`user://*_settings.cfg`).
- **3 paletas tácticas** por juego, incluyendo una paleta de **Alto Contraste (Baja Visión)** y diferenciación por forma + color.
- **Movimiento Reducido** y **audio procedural** con opción de silenciar (`Muted`).
- **Instrucciones integradas (`F1` / botón `Instrucciones (?)`)**, pausa y pantalla de **Créditos y Herramientas**.

## Lanzador en Linux

Desde la raíz del repositorio puedes iniciar **AI-Games Hub** o cualquiera de los 23 juegos nativos con:

```bash
./lanzar-linux.sh
```

## Estructura de ramas

- `main`: versiones estables publicadas (`v1.0.0`).
- `develop`: rama de integración previa a lanzamiento.
- `cmayorga`: rama principal de trabajo y desarrollo activo.

## Binarios y GitHub Releases

Los binarios compilados (`*.exe`, `*.x86_64`, `*.pck`, `*.dll`, `*.deb`, `*.zip`, salidas en `build/`, `bin/`, `obj/`, `.godot/`) están excluidos del control de versiones mediante [`.gitignore`](.gitignore). Las pruebas unitarias de las 24 soluciones `.sln` se ejecutan automáticamente en cada push/PR mediante [`.github/workflows/ci-tests.yml`](.github/workflows/ci-tests.yml), y los instaladores para Linux (`.deb`) y Windows 11 (`.exe` vía Inno Setup 6) se construyen mediante [`.github/workflows/release-ai-games.yml`](.github/workflows/release-ai-games.yml). Consulta el estado y la hoja de ruta completa en [`docs/PROPUESTA_MEJORAS_TODOS_LOS_JUEGOS.md`](docs/PROPUESTA_MEJORAS_TODOS_LOS_JUEGOS.md).

## Autoría y Herramientas

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **LinkedIn:** [linkedin.com/in/carlos-mayorga-hernández](https://www.linkedin.com/in/carlos-mayorga-hernández)
- **Licencia:** [GNU GPL-3.0](LICENSE)
- **Stack unificado:** Godot Engine 4.5 (.NET), C# / .NET 8, xUnit, GLSL 2D (ATC), Bash / PowerShell / `dpkg-deb` / Inno Setup 6, GitHub Actions.
- **Desarrollo asistido por IA:** Google Antigravity / Google Gemini.
