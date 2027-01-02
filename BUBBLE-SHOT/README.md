# Bubble Shot — Cañón Arcade v1.0.0

Juego #13 de la serie **AI-Games**, estandarizado en **Godot 4.5 .NET**, **C# / .NET 8** y **xUnit**, con accesibilidad para baja visión y daltonismo, audio procedural e instaladores nativos para **Linux (`.deb`)** y **Windows 11 (`.zip` / Inno Setup `.exe`)**.

## Características principales

- **Grilla hexagonal exacta (`HexGrid`)** a 120 Hz con paridad de filas alternada (`8 / 7` columnas), vecinos simétricos y `PrependRow` que preserva la posición horizontal en modo Infinito.
- **3 modos de juego:**
  - **Puzzles (20 niveles en 4 capítulos):** *Academia del Cañón*, *Maestría de Rebotes*, *Fortaleza de Piedra* y *Gran Maestro*.
  - **Infinito Arcade:** presión continua con inserción de nuevas filas superiores.
  - **Versus 2P Local:** dos tableros lado a lado con envío de filas de ataque al rival (avalanchas de `≥ 3` burbujas caídas o limpiezas de `≥ 5` burbujas; cada 7 burbujas pendientes añaden 1 fila nueva al fallar).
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

| Acción | 1J (Ratón / Teclado) | Versus 2P — J1 | Versus 2P — J2 |
|---|---|---|---|
| Apuntar cañón | Cursor o `←`/`→` o `A`/`D` | `A` / `D` | `←` / `→` |
| Disparar burbuja | Clic izq. o `Espacio`/`Enter`/`W`/`↑` | `W` / `Espacio` | `↑` / `Enter` |
| Intercambiar burbuja (`Swap`) | Clic der. o `C`/`Tab`/`Shift`/`S`/`↓` | `C` / `Tab` | `Shift` |
| Instrucciones | Botón `?` o `F1` | `F1` | `F1` |
| Pausa y ajustes | Botón `Pausa` o `P` / `Esc` | `P` / `Esc` | `P` / `Esc` |
| Zoom global | `A-` / `%` / `A+` o `Ctrl++ / Ctrl+- / Ctrl+0` | idem | idem |
| Silenciar audio | Botón `🔊/🔇` o `M` | `M` | `M` |

## Autoría y documentación

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **Licencia:** MIT — ver [CREDITS.md](CREDITS.md)
- **Diseño y arquitectura:** [GDD.md](docs/GDD.md) · [INTERFAZ.md](docs/INTERFAZ.md) · [ARQUITECTURA.md](docs/ARQUITECTURA.md) · [CHECKLIST.md](docs/CHECKLIST.md)

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
