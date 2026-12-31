# F1 — Gran Premio Táctico `v1.0.0`

Simulador táctico 2D de Fórmula 1 construido en **Godot 4.5 .NET** y **C# .NET 8** dentro de la serie **AI-Games**.

## Características principales

- **24 circuitos reales del calendario 2025–2026** con trazados cerrados Catmull-Rom remuestreados por longitud de arco, incluyendo el cruce en puente en figura 8 de **Suzuka** (`AllowsBridgeCrossing = true`), metadatos reales de longitud, curvas, zonas DRS, vueltas, altitud y probabilidad de lluvia.
- **Parrilla de 20 monoplazas** (10 escuderías reales: Red Bull, Ferrari, McLaren, Mercedes, Aston Martin, Alpine, Williams, Racing Bulls, Haas y Sauber, con libreas de 3 tonos y 20 pilotos reales) con IA competitiva, frenado por curvatura, adelantamientos laterales, DRS/ERS y paradas estratégicas en boxes.
- **Física 2D Pacejka-lite** con carga aerodinámica proporcional a $v^2$, **densidad del aire según altitud** (Ciudad de México a 2240 m ofrece menos resistencia y mayor velocidad punta), 5 compuestos de neumático (`S/M/H/I/W`) con ventana térmica, desgaste por rueda e hidroplaneo en lluvia.
- **Secuencia de salida de 5 luces rojas**, banderas dinámicas (`Verde`, `Amarilla`, `VSC`, `Safety Car`, `Azul`, `Cuadros`), daño/reparación de **alerón delantero** (`FrontWingHealth`, reparado automáticamente al 100% en boxes), **rebufo aerodinámico** (`SlipstreamActive` a `< 35 m` y `< 22°`), `DRS`, recuperación `MGU-K` ERS, limitador de pit lane (`80 km/h`) y radio del ingeniero en español.
- **Modos de juego**: **Gran Premio**, **Clasificación**, **Clasificación a 1 vuelta (`Qualy`)** que calcula la parrilla de 20 coches, **Campeonato 24 GP**, **Contrarreloj (`Ghost Lap`)** con grabación y reproducción de coche fantasma translúcido, y **2 Jugadores Local (`Local2P`)** (`WASD` para P1 vs `Flechas` para P2).
- **4 vistas intercambiables (`V`):** **Arcade 3D** (defecto, vista trasera pseudo-3D estilo *Super Monaco GP / OutRun*), **2D Racing** (vista cenital estilo *Ultimate Racing 2D / GeneRally* con cámara *look-ahead*, encuadre dinámico 2P, grava, pianos rojo/blanco, marcas de neumático persistentes, estela de rebufo y coche fantasma), **Arcade 2D** (cenital cercana `10.5 px/m`) y **Mapa del Circuito** panorámico.
- **Accesibilidad**: zoom global de interfaz `100%–200%` (`A- / Zoom% / A+` y `Ctrl++ / Ctrl+- / Ctrl+0`), 3 paletas (`Transmisión TV F1`, `Muro de Boxes P31`, `Alto Contraste`), modo de movimiento reducido, y popup flotante al `>= 200%` en la torre de tiempos.

## Comandos

```bash
dotnet test F1.sln
dotnet build F1.sln -c Release
dotnet build F1.csproj -c Release
./scripts/build.sh sim-only
```

## Autor y licencia

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **Licencia:** MIT — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)
