# F1 — Gran Premio Táctico `v1.0.0`

Simulador táctico 2D de Fórmula 1 construido en **Godot 4.5 .NET** y **C# .NET 8** dentro de la serie **AI-Games**.

## Características principales

- **24 circuitos reales del calendario 2025–2026** con trazados cerrados Catmull-Rom remuestreados por longitud de arco, incluyendo el cruce en puente en figura 8 de **Suzuka** (`AllowsBridgeCrossing = true`), metadatos reales de longitud, curvas, zonas DRS, vueltas, altitud y probabilidad de lluvia.
- **Parrilla de 20 monoplazas** (10 escuderías reales: Red Bull, Ferrari, McLaren, Mercedes, Aston Martin, Alpine, Williams, Racing Bulls, Haas y Sauber, con libreas de 3 tonos y 20 pilotos reales) con IA competitiva, frenado por curvatura, adelantamientos laterales, DRS/ERS y paradas estratégicas en boxes.
- **Física 2D Pacejka-lite** con carga aerodinámica proporcional a $v^2$, **densidad del aire según altitud** (Ciudad de México a 2240 m ofrece menos resistencia y mayor velocidad punta), 5 compuestos de neumático (`S/M/H/I/W`) con ventana térmica, desgaste por rueda e hidroplaneo en lluvia.
- **Secuencia de salida de 5 luces rojas**, banderas dinámicas (`Verde`, `Amarilla`, `VSC`, `Safety Car`, `Azul`, `Cuadros`), rebufo, `DRS`, recuperación `MGU-K` ERS, limitador de pit lane (`80 km/h`) y radio del ingeniero en español.
- **3 vistas intercambiables (`V`):** **Arcade 3D** (defecto, vista trasera pseudo-3D estilo *Super Monaco GP / OutRun* con horizonte temático por circuito, pianos, pórticos DRS/Meta, aviso de curvas, rivales en perspectiva y monoplaza grande con alerón DRS animado), **Arcade 2D** (cenital cercana `10.5 px/m` con monoplazas grandes) y **Mapa del Circuito** panorámico.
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
