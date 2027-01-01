# F1 — Gran Premio Táctico `v1.0.0`

Simulador táctico cenital 2D de Fórmula 1 al estilo **Ultimate Racing 2D / GeneRally**, construido en **Godot 4.5 .NET** y **C# .NET 8** dentro de la serie **AI-Games**.

## Características principales

- **Vista cenital `2D Racing` por defecto (`V` para cambiar, `O` para rotar):** cámara suave con *look-ahead*, zoom dinámico según la velocidad, orientación fija norte arriba (estilo *GeneRally*) o rotada con el monoplaza (`O`), y encuadre automático en modo 2 jugadores local. Mantiene las otras vistas: **Arcade 2D**, **Mapa del Circuito** y **Arcade 3D**.
- **Circuito procedural estilo Ultimate Racing 2D:** asfalto con textura/ruido sutil, líneas de borde, pianos rojo/blanco en curvas, escapatorias de grava y césped con textura, muros y barreras de neumáticos, tribunas con público, 20 casillas de parrilla pintadas, línea de meta a cuadros, calle de boxes con garajes por escudería y sombras bajo los coches.
- **Monoplazas cenitales y efectos:** alerón delantero (con daño visual) y trasero (con flap DRS), 4 ruedas que giran con el volante y aro de compuesto, librea real de 3 tonos, número y casco del piloto. Efectos procedurales: humo de neumático al bloquear/derrapar, polvo fuera de pista, chispas al rozar o impactar, marcas de neumático persistentes diferenciadas por superficie, estela de lluvia y estela de rebufo.
- **24 circuitos reales del calendario 2025–2026** con trazados cerrados Catmull-Rom remuestreados por longitud de arco, incluyendo el cruce en puente en figura 8 de **Suzuka** (`AllowsBridgeCrossing = true`), metadatos reales de longitud, curvas, zonas DRS, vueltas, altitud y probabilidad de lluvia.
- **Parrilla de 20 monoplazas** (10 escuderías reales y 20 pilotos con libreas de 3 tonos) con IA competitiva, errores ocasionales (influidos por desgaste, lluvia y habilidad), salida escalonada tras las 5 luces rojas, frenado por curvatura, adelantamientos laterales, DRS/ERS y paradas estratégicas en boxes.
- **Física independiente del framerate (paso fijo 60 Hz):** modelo 2D Pacejka-lite con sobreviraje/derrape controlable, agarre diferenciado por superficie (`Asfalto`, `Piano`, `Grava`, `Césped`, `Pit`), colisiones coche-coche y coche-muro con rebote y daño de alerón/carrocería (reparados al 100% en boxes), y **recuperación suave** si el coche sale de pista para que nunca quede atascado.
- **Carrera larga y modos de juego:** duración configurable (`Sprint 3v`, `Rápida 5v`, `Media 12v`, `Larga 25%`, `Muy larga 50%`, `Distancia real 100%`). Modos: **Gran Premio**, **Clasificación** (incluye Qualy a 1 vuelta para definir parrilla), **Campeonato 24 GP**, **Contrarreloj (`Ghost Lap`)** y **2 Jugadores Local (`Local2P`)** (`WASD` P1 vs `Flechas` P2).
- **HUD estilo UR2D y accesibilidad:** posición, vueltas, tiempos de vuelta/sector con colores (púrpura/verde/amarillo), indicador de velocidad/marcha, barras de neumático y daño, mensajes de carrera, minimapa con puntos de coches, zoom global de interfaz `100%–200%` (`A- / Zoom% / A+` y `Ctrl++ / Ctrl+- / Ctrl+0`), 3 paletas (`Transmisión TV F1`, `Muro de Boxes P31`, `Alto Contraste`), movimiento reducido y popup flotante al `>= 200%` en la torre de tiempos.

## Comandos

```bash
dotnet test F1.sln
dotnet build F1.sln -c Release
dotnet build F1.csproj -c Release
./scripts/build.sh all
```

## Autor y licencia

- **Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))
- **Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)
- **Licencia:** GNU GPL-3.0 — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (GPL-3.0)
