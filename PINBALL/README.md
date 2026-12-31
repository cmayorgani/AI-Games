# Pinball — Mesa Arcade v1.0.0

Pinball arcade 2D desarrollado sobre el stack estandarizado **Godot 4.5 .NET** + **C# .NET 8** + **xUnit** de la serie **AI-Games**.

## Características principales

- **Motor físico puro a 240 Hz (`Pinball.Simulation`)**: sub-stepping fijo `1 / 240 s` sin túneles, compuerta unidireccional en el carril del émbolo, colisión bola-vs-cápsula de flipper con velocidad angular real (`ω × r`) y capacidad de atrapar/frenar la bola (*cradling*), además de colisión elástica bola-vs-bola en **Multibola**.
- **3 mesas distintas (`TableCatalog`)**:
  1. **Neón Arcade 1985** (`neon-arcade`): física equilibrada clásica.
  2. **Estación Espacial P31** (`space-p31`): mayor gravedad, bumpers cerrados y rebote rápido.
  3. **Mesa Clásica Alto Contraste** (`classic-contrast`): flippers más amplios y máxima legibilidad.
- **Elementos clásicos arcade**:
  - Émbolo (Plunger) con carga progresiva `0..100 %` y **Skill Shot**.
  - 3 **Pop Bumpers** radiales (`100 × mult`).
  - 2 **Slingshots** triangulares activos (`150 × mult`).
  - 4 **Drop Targets** abatibles (`250 × mult`); completar el banco avanza el multiplicador (`1→2→3→5→8`), reinicia los blancos, otorga `2,000 × mult` y dispara **MULTIBOLA** (hasta 3 bolas simultáneas + **JACKPOT 10,000**).
  - 3 carriles superiores **A-I-G** con **lane change** (rotan con los flippers); completarlos da `+5,000` y sube el multiplicador.
  - **Ball Save (8 s)** tras cada lanzamiento, **Nudge / Tilt** con ventana de advertencias, **Bola Extra** a los `50,000` pts y resumen final de partida.
- **Interfaz Godot 4.5 (`Pinball.GodotUi`)**: mesa vectorial reactiva, panel lateral **Dot-Matrix Display (DMD)**, 3 paletas (Neón Arcade 1985, Estación P31, Alto Contraste), zoom global `100 %–200 %`, modo de movimiento reducido y sintetizador procedural `AudioStreamGenerator`.

## Controles

| Acción | Teclas / Ratón |
| --- | --- |
| Flipper izquierdo | `←` / `Z` / `Shift Izq` / clic mitad izquierda |
| Flipper derecho | `→` / `M` / `/` / `Shift Der` / clic mitad derecha |
| Émbolo (Plunger) | Mantener y soltar `Espacio` o `↓` |
| Nudge (empujón) | `X` o `↑` (3 rápidos activan `TILT`) |
| Pausa / Ajustes | `P` o `Esc` |
| Instrucciones | `F1` |
| Reiniciar | `R` |
| Zoom global | `Ctrl++` / `Ctrl+-` / `Ctrl+0` |

## Compilación y pruebas

```bash
dotnet test Pinball.sln
dotnet build Pinball.sln -c Release
dotnet build Pinball.csproj -c Release
./scripts/build.sh sim-only
```

## Autoría y licencia

- Autor: **Carlos Mayorga Hernández (@cmayorgani)**
- Repositorio: https://github.com/cmayorgani/AI-Games
- Licencia: **MIT** — `Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)`
- Herramientas: Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini
