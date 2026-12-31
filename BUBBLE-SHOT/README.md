# Bubble Shot — Cañón Arcade v1.0.0

Juego #13 de la serie **AI-Games**, estandarizado en **Godot 4.5 .NET**, **C# / .NET 8** y **xUnit**, con accesibilidad para baja visión y daltonismo, audio procedural e instaladores nativos para **Linux (`.deb`)** y **Windows 11 (`.zip` / Inno Setup `.exe`)**.

## Características principales

- **Grilla hexagonal exacta (`HexGrid`)** a 120 Hz con paridad de filas alternada (`8 / 7` columnas), vecinos simétricos y `PrependRow` que preserva la posición horizontal en modo Infinito.
- **2 modos de juego:**
  - **Puzzles (20 niveles en 4 capítulos):** *Academia del Cañón*, *Maestría de Rebotes*, *Fortaleza de Piedra* y *Gran Maestro*.
  - **Infinito Arcade:** presión continua con inserción de nuevas filas superiores.
- **Mira predictiva y *Bank Shots*:** guía en 3 modos (`Completa` con burbuja fantasma, `UnRebote`, `Corta`) compartiendo el mismo *ray-step* que el proyectil en vivo (`±78°`). Bonus de **+250 pts** y energía extra por tiros con rebote.
- **Avalanchas cuadráticas:** BFS desde el techo; las burbujas desconectadas caen con gravedad y otorgan `200·n + 50·n·(n-1)/2` puntos.
- **4 burbujas especiales** cargadas con el medidor de energía (`100%`): `✹ Bomba`, `✦ Arcoíris`, `═ Láser de Fila` y `◌ Borrador de Color` (además de obstáculos `⛨ Piedra`).
- **Accesibilidad:** zoom global `100%–200%` (`A- / % / A+`, `Ctrl++ / Ctrl+- / Ctrl+0`), 3 paletas (*Neón Cristal*, *Arcade Retro*, *Alto Contraste / Baja Visión*), **símbolos geométricos** (`★ ◆ ▲ ◎ ■ ✚`) para daltonismo, `Movimiento Reducido`, audio procedural con silencio (`M`) y modal de instrucciones (`F1` / `?`).

## Compilar y probar

```bash
./scripts/build.sh test       # Ejecuta pruebas xUnit
./scripts/build.sh build      # Compila Release (.sln y .csproj)
./scripts/build.sh all        # Tests + Release + Exportación Linux/Windows + .deb + .zip
```

## Controles

| Acción | Ratón | Teclado |
|---|---|---|
| Apuntar cañón | Mover cursor dentro del tablero | `←` / `→` o `A` / `D` |
| Disparar burbuja | Clic izquierdo | `Espacio` / `Enter` / `W` / `↑` |
| Intercambiar burbuja (`Swap`) | Clic derecho | `Shift` / `C` / `S` / `↓` |
| Instrucciones | Botón `?` | `F1` |
| Pausa y ajustes | Botón `Pausa` | `P` / `Esc` |
| Zoom global | Botones `A-` / `%` / `A+` | `Ctrl++` / `Ctrl+-` / `Ctrl+0` |
| Silenciar audio | Botón `🔊/🔇` | `M` |

## Autoría y documentación

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **Licencia:** MIT — ver [CREDITS.md](CREDITS.md)
- **Diseño y arquitectura:** [GDD.md](docs/GDD.md) · [INTERFAZ.md](docs/INTERFAZ.md) · [ARQUITECTURA.md](docs/ARQUITECTURA.md) · [CHECKLIST.md](docs/CHECKLIST.md)
