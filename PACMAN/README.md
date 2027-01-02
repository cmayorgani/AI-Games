# Pac-Man — Laberinto Arcade

**Versión:** 1.0.0  
**Serie:** AI-Games Series

Juego arcade 2D construido sobre el stack **Godot 4.5 (.NET)** / **C# .NET 8** con **4 laberintos 28×31 verificados**, **IA auténtica de fantasmas de 1980** (*Blinky, Pinky, Inky y Clyde*), **overlay opcional en vivo de objetivos de IA (`T`)**, **3 paletas accesibles** y **audio procedural**.

## Características v1.0.0

- **4 Laberintos `28×31` verificados con BFS:**
  1. `classic` — Clásico 1980
  2. `double-tunnel` — Doble Túnel
  3. `central-vault` — Bóveda Central
  4. `neon-stadium` — Estadio Neón
- **Inteligencia artificial auténtica 1980:** look-ahead de 1 casilla por distancia euclidiana, orden de desempate clásico `Up → Left → Down → Right`, regla anti-reversión y reversión forzada en cambios globales `Scatter ↔ Chase`.
  - **Blinky (Rojo):** apunta directo a Pac-Man y activa **Cruise Elroy** al quedar pocas bolas (ignora `Scatter` y acelera).
  - **Pinky (Rosa):** embosca 4 casillas delante de la dirección de Pac-Man.
  - **Inky (Cian):** pivote 2 casillas delante de Pac-Man y duplica el vector desde Blinky (`2 * pivot - blinky`).
  - **Clyde (Naranja):** persigue cuando está a `> 8` casillas y huye a la esquina inferior izquierda `(0, 30)` cuando está a `<= 8`.
- **Overlay en vivo de objetivos de IA (`T`):** líneas punteadas, miras con iniciales y vector de pivote de Inky usando exactamente la misma función `GhostAi.ComputeTargetTile` de la simulación.
- **Jugabilidad completa:** búfer de entrada para curvas suaves, wrap-around en túneles laterales con penalización de velocidad para fantasmas (`50%`), energizers con combo `200 → 400 → 800 → 1600`, fantasmas comidos regresando en ojos a la puerta, frutas bonus (`100` a `5000 pts`) a las `70` y `170` bolas, vida extra a los `10,000 pts`, récord persistente y resumen de fin de partida.
- **Accesibilidad:** 3 paletas (`Arcade Clásico 1980`, `Laberinto P31 (Verde)`, `Alto Contraste (Baja Visión)`), iniciales visibles en fantasmas (`B/P/I/C`), zoom global `100%–200%`, modo movimiento reducido y audio silenciable.

## Documentación

- [Diseño del juego (GDD)](docs/GDD.md)
- [Especificación de interfaz](docs/INTERFAZ.md)
- [Arquitectura técnica](docs/ARQUITECTURA.md)
- [Checklist de verificación](docs/CHECKLIST.md)
- [Créditos y autoría](CREDITS.md)
- [Guía de builds e instaladores](build/README.md)

## Comandos de compilación y pruebas

```bash
# Ejecutar pruebas unitarias y compilar C# + Godot C# en Release
./scripts/build.sh sim-only

# Exportar binarios nativos (requiere Godot 4.5 .NET / mono y plantillas 4.5.stable.mono)
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh linux
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh windows
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh all
```

## Autoría y Licencia

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** https://github.com/cmayorgani/AI-Games
- **Licencia:** GNU GPL-3.0 · Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (GPL-3.0)
- **Herramientas:** Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini
