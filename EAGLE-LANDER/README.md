# Eagle Lander — Descenso Lunar (`v1.0.0`)

Simulador 2D de descenso lunar y planetario perteneciente a la **AI-Games Series**, migrado y estandarizado al stack **Godot 4.5 .NET · C# .NET 8 · xUnit**.

> **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
> **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)  
> **Licencia:** MIT — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)  
> **Herramientas:** Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini

## Características principales

- **5 astros reales ordenados por dificultad:**
  1. **Luna** (*Mar de la Tranquilidad*, `1.62 m/s²`, Fácil) — sin atmósfera ni viento.
  2. **Europa** (*Grietas Hielo*, `1.31 m/s²`, Media) — plataformas más estrechas sobre hielo.
  3. **Marte** (*Cráter Jezero*, `3.72 m/s²`, Alta) — atmósfera tenue con arrastre y viento lateral.
  4. **Titán** (*Lagos de Metano*, `1.35 m/s²`, Difícil) — niebla densa y ráfagas variables.
  5. **Tierra** (*Plataforma Oceánica*, `9.81 m/s²`, Experto) — alta gravedad, viento marino y barcaza oscilante.
- **2 modos de control:**
  - **Clásico Asistido:** `←` / `→` propulsores laterales, `↑` motor principal (cápsula vertical).
  - **Simulación Apollo:** `Q`/`E` o `←`/`→` rotación RCS, `W`/`S` o `↑`/`↓` empuje continuo `0%–100%`, inclinación segura `≤ 6°`.
- **Física determinista (`1/120 s`):** masa variable (`DryMass + FuelMass`), estimación de `Δv` (Tsiolkovsky), viento, arrastre atmosférico, polvo de regolito bajo `30 m` AGL, arco balístico predictivo y `PathHistory`.
- **Consola DSKY + alarmas Apollo `1201`/`1202`:** telemetría con insignias de forma + color (`✓` / `▲` / `✕`) y botón **`PRO (Enter)`**.
- **Minimapa superior, cámara adaptativa y zoom manual:** perfil completo del terreno con flecha hacia el pad más cercano, zoom suave por altitud, rueda del ratón y doble clic para restablecer.
- **Audio procedural:** `AudioStreamGenerator` sin archivos externos (motor proporcional al empuje, RCS, ping de altímetro, alarma, aterrizaje e impacto).
- **Accesibilidad:** 3 paletas (`Apollo P31`, `Ámbar DSKY`, `Alto Contraste`), zoom global `100%–200%` (`A-` / `Zoom %` / `A+` o `Ctrl++` / `Ctrl+-` / `Ctrl+0`), modo de movimiento reducido y silenciado persistidos en `user://eagle_lander_settings.cfg`.

## Estructura del proyecto

```text
EAGLE-LANDER/
├── EagleLander.sln
├── EagleLander.csproj
├── project.godot
├── Main.tscn / Main.cs
├── export_presets.cfg
├── assets/eagle-lander-icon.svg
├── src/
│   ├── EagleLander.Simulation/   # Núcleo C# puro (.NET 8, sin dependencias de Godot)
│   └── EagleLander.Godot/        # UI Godot 4.5, lienzo, DSKY, audio y modales
├── tests/
│   └── EagleLander.Simulation.Tests/  # Pruebas deterministas xUnit
├── scripts/build.sh
├── packaging/                    # Instaladores Linux (.deb) y Windows (.zip / Inno Setup)
└── docs/                         # GDD, INTERFAZ, ARQUITECTURA, CHECKLIST
```

## Compilación y pruebas

```bash
dotnet test EagleLander.sln
dotnet build EagleLander.sln -c Release
dotnet build EagleLander.csproj -c Release
```

Para exportar binarios e instaladores (requiere Godot 4.5 .NET y plantillas `4.5.stable.mono`):

```bash
./scripts/build.sh sim-only
./scripts/build.sh linux
./scripts/build.sh windows
./scripts/build.sh installers
```

## Atajos de teclado

| Tecla | Acción |
| --- | --- |
| `Espacio` | Iniciar descenso (en estado `PREPARADO`) |
| `↑` / `W` | Motor principal / aumentar empuje |
| `↓` / `S` | Reducir empuje (`Simulación Apollo`) |
| `←` / `A`, `→` / `D` | Propulsores laterales (`Clásico`) / rotación RCS (`Apollo`) |
| `Q` / `E` | Rotación RCS (`Simulación Apollo`) |
| `Enter` | `PRO` — reconocer alarma Apollo `1201`/`1202` |
| `P` / `Esc` | Pausa y ajustes / cerrar modal superior |
| `R` | Reiniciar con la misma semilla |
| `F1` | Abrir o cerrar instrucciones |
| `Ctrl++` / `Ctrl+-` / `Ctrl+0` | Zoom global de pantalla (`100%–200%`) |

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
