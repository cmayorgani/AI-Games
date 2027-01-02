# Pong — Duelo Arcade v1.0.0

Duelo arcade clásico 2D (**#12** de la serie **AI-Games**) desarrollado sobre el stack estandarizado **Godot 4.5 .NET** + **C# .NET 8** + **xUnit**.

## Características principales

- **Simulación pura a 120 Hz (`Pong.Simulation`)**: sub-stepping automático anti-*tunneling*, rebote continuo en paleta hasta **±60°** según el punto de impacto y rampa progresiva de velocidad por **rally** con tope máximo (`MaxBallSpeed`).
- **Efecto English dinámico**: la velocidad vertical de la paleta al golpear imprime `Spin` que curva la trayectoria de la bola en vuelo, con decaimiento suave y límite de seguridad.
- **Saque justo y determinista**: pausa de **0.9 s** tras cada punto y ángulo aleatorio **±18°** (según semilla) dirigido hacia el jugador que concedió el punto.
- **Modos de juego**:
  - **1P vs IA** en 4 niveles justos (`Facil`, `Normal`, `Dificil`, `Maestro`) con velocidad limitada, tiempo de reacción e imprecisión acotada.
  - **2P Local** simultáneo (`W`/`S` para Jugador 1, `↑`/`↓` para Jugador 2).
- **Objetivos de puntaje configurables**: `5`, `7`, `11` o `15` puntos.
- **4 modificadores arcade** (+ `ClasicoPuro`):
  - **Bumpers Centrales**: 2 obstáculos circulares elásticos en la línea media.
  - **Multibola Rally**: al alcanzar **8 golpes** en un rally aparece una segunda bola activa.
  - **Palas Encogibles**: las palas se reducen progresivamente tras cada punto y múltiplos de rally (con altura mínima segura).
  - **Paredes Portal**: los bordes superior e inferior hacen *wrap* vertical en lugar de rebotar.
- **Accesibilidad e interfaz (`Pong.Godot`)**: 3 paletas (*CRT Retro Clásico*, *Neón Cian/Magenta*, *Alto Contraste*), zoom global `100 %–200 %`, opción de reducir movimiento, marcador gigante retro de 7 segmentos, audio procedural `AudioStreamGenerator`, estelas, chispas e indicador visual de efecto *spin*.

## Controles

| Acción | Teclas |
| --- | --- |
| Jugador 1 (Izquierda) | `W` / `S` (en 1P también `↑` / `↓`) |
| Jugador 2 (Derecha, 2P Local) | `↑` / `↓` |
| Instrucciones (toggle) | `F1` o botón `?` |
| Pausa / Ajustes | `P` o `Esc` |
| Silenciar audio | `M` |
| Revancha rápida | `R` (en resumen o partida) |
| Zoom global | `Ctrl++` / `Ctrl+-` / `Ctrl+0` |

## Compilación y pruebas

```bash
dotnet test Pong.sln -c Release
dotnet build Pong.sln -c Release
dotnet build Pong.csproj -c Release
./scripts/build.sh test
./scripts/build.sh build
```

## Autoría y licencia

- **Autor**: Carlos Mayorga Hernández (`@cmayorgani`)
- **Repositorio**: https://github.com/cmayorgani/AI-Games
- **Licencia**: MIT — `Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)`
- **Herramientas**: Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
