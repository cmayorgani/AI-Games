# Run Horse — Hipódromo Táctico (`v1.0.0`)

**Serie:** AI-Games Series (`v1.0.0`)  
**Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
**Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)  
**Licencia:** [MIT](../LICENSE)  
**Stack:** Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini

Juego nativo de carreras de caballos que combina un **Sorteo Justo CSPRNG** 100% equiprobable con un modo **Grand Prix Táctico** (resistencia, estilos de ritmo, rebufo, agotamiento y sprint interactivo), torneos de Copa, multijugador local y repetición **Foto-Finish 0.5x**.

## Características principales

- **12 caballos** con nombres personalizables (los 6 originales: *Sol de Oro, Brisa, Trueno, Canela, Luna, Cometa* + 6 nuevos: *Relámpago, Estrella, Viento Sur, Ámbar, Zafiro, Sombra*).
- **6 patrones geométricos de chaquetilla (seda)** para accesibilidad daltónica: `Solid`, `Stripes`, `Diamonds`, `Stars`, `Chevrons`, `Hoops`.
- **Dos modos de juego:**
  - **Sorteo Justo (predeterminado):** permutación y carriles mezclados con `System.Security.Cryptography.RandomNumberGenerator.GetInt32` (Fisher-Yates). Cero favoritos ocultos y cero sesgo de carril.
  - **Grand Prix Táctico:** resistencia (`Stamina`), estilos `Punta` / `Acecho` / `Remate`, rebufo (`drafting`) detrás del pelotón, penalización por agotamiento (`bonk`) al llegar a `0` y botón/tecla **Sprint (`Espacio`)**.
- **Pistas y clima:** `Césped`, `Arena`, `Sintética` × `Seco`, `Húmedo`, `Barro` × `1000 m`, `1600 m`, `2400 m`.
- **Formatos y multijugador local:** Carrera única, Copa 3 o Copa 5 (`10-6-4-2-1` puntos), de 4 a 8 carriles y de 1 a 6 jugadores locales opcionales.
- **Foto-Finish 0.5x:** registro de tiempos en ms, diferencia en cuerpos, instantáneas de carrera y repetición de la recta final en cámara lenta.
- **Relato en vivo en español** con cambios de líder, fases y remates.
- **Accesibilidad integrada:** zoom global `100%–200%`, lupa flotante `≥ 200%` sobre tarjetas sin alterar el zoom global, 3 paletas (incluyendo **Alto Contraste (Baja Visión)**), modo **Movimiento reducido** y audio procedural con botón de silencio (`user://run_horse_settings.cfg`).

## Atajos de teclado

| Tecla | Acción |
| --- | --- |
| `Espacio` | Iniciar nueva carrera (en espera) / Activar **Sprint** (en Grand Prix Táctico) |
| `R` | Nueva carrera / Siguiente fecha de Copa |
| `P` / `Esc` | Pausa y Ajustes / Cerrar modal superior |
| `F1` | Abrir o cerrar Instrucciones |
| `Ctrl++` / `Ctrl+-` / `Ctrl+0` | Ajustar o restablecer zoom global (`100%–200%`) |

## Compilación y pruebas

```bash
dotnet test RunHorse.sln
dotnet build RunHorse.sln -c Release
dotnet build RunHorse.csproj -c Release
./scripts/build.sh sim-only
```

Consulta [build/README.md](build/README.md) para los comandos de exportación e instaladores nativos Linux (`.deb`) y Windows 11 (`.zip` / Inno Setup).

## Documentación

- [docs/GDD.md](docs/GDD.md) — Diseño del juego y reglas de simulación
- [docs/INTERFAZ.md](docs/INTERFAZ.md) — Especificación de interfaz, paletas y accesibilidad
- [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md) — Arquitectura Godot 4.5 .NET + C# puro
- [docs/CHECKLIST.md](docs/CHECKLIST.md) — Checklist de estandarización y verificación
- [CREDITS.md](CREDITS.md) — Créditos y licencias

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
