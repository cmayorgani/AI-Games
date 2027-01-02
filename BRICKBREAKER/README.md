# BrickBreaker — Muro Arcade (`v1.0.0`)

Juego **#11** de la serie **AI-Games** por **Carlos Mayorga Hernández (@cmayorgani)**.
Rompeladrillos arcade determinista a **120 Hz** en **Godot 4.5 .NET + C# .NET 8**, con **20 niveles diseñados a mano** (fortalezas blindadas en los niveles 10 y 20), física con *sub-stepping*, rebote por zonas (±65°) con *English*, guardia anti-bucle horizontal, **5 tipos de ladrillo**, **7 cápsulas funcionales**, audio procedural y accesibilidad completa.

## Características principales

- **20 niveles arcade únicos** (`LevelCatalog`), incluyendo las fortalezas blindadas **Nivel 10: Fortaleza de Hierro** y **Nivel 20: Ciudadela Suprema**.
- **Física pura a 120 Hz con sub-stepping** (cero *tunneling* a altas velocidades) y determinismo por semilla.
- **Rebote por zonas (±65°) + English** (transferencia de velocidad lateral de la paleta) + **guardia anti-bucle horizontal**.
- **5 tipos de ladrillo accesibles (color + forma):**
  - `Standard` (1 HP)
  - `Armored` (2–3 HP con grietas progresivas y pips de vida)
  - `Indestructible` (acero con remaches, inmune a bolas y láser; no bloquea completar el nivel)
  - `Explosive` (reacción en cadena 3×3)
  - `PowerBrick` (estrella animada, suelta cápsula garantizada)
- **7 cápsulas funcionales:** `M` Multibola (hasta 3), `L` Láser dual, `C` Catch, `W` Expand, `S` Slow, `F` Fireball perforante (8 s), `E` ExtraLife (+1 vida).
- **Accesibilidad:** zoom global `100%–200%` (`A- / Zoom % / A+`, `Ctrl++ / Ctrl+- / Ctrl+0`), 3 paletas (*Neón Arcade*, *Fósforo P31*, *Alto Contraste*), movimiento reducido y silencio (`M`).
- **Controles:** teclado (`←/→`, `A/D`, `Space`) + opción de paleta por ratón (`UseMousePaddle`).

## Comandos rápidos

```bash
./scripts/build.sh test        # Pruebas unitarias xUnit (Release)
./scripts/build.sh build       # Compilación Release de BrickBreaker.sln y BrickBreaker.csproj
./scripts/build.sh linux       # Exporta build/linux/BrickBreaker-Linux.x86_64
./scripts/build.sh windows     # Exporta build/windows/BrickBreaker-Windows.exe
./scripts/build.sh installers  # Genera .deb y paquete .zip de Windows
./scripts/build.sh all         # Pipeline completo
```

## Estructura

- `src/BrickBreaker.Simulation/` — Simulación pura C# .NET 8 (120 Hz, sin dependencia de Godot).
- `tests/BrickBreaker.Simulation.Tests/` — Pruebas xUnit deterministas.
- `src/BrickBreaker.Godot/` — UI vectorial, paletas, audio procedural, ajustes y overlays.
- `Main.cs` / `Main.tscn` — Punto de entrada y bucle principal en Godot 4.5 .NET.
- `packaging/` — Empaquetadores nativos Linux (`.deb`) y Windows (`.zip` / `.iss`).
- `docs/` — GDD, interfaz, arquitectura y checklist de calidad.

## Créditos y licencia

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** https://github.com/cmayorgani/AI-Games
- **Licencia:** MIT — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)
- **Herramientas:** Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
