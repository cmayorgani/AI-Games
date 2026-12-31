# Créditos y Atribuciones — ATC v1.0.0

**Serie:** AI-Games Series (`v1.0.0`)  
**Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
**Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)  
**LinkedIn:** [linkedin.com/in/carlos-mayorga-hernández](https://www.linkedin.com/in/carlos-mayorga-hernández)  
**Licencia:** [MIT](../LICENSE)

## Motor y herramientas de desarrollo

- **Motor gráfico y UI:** Godot Engine 4.5 (.NET) — `Godot.NET.Sdk/4.5.0`
- **Lenguaje y dominio:** C# / .NET 8 (`net8.0`)
- **Gráficos de radar PPI:** GLSL 2D CanvasItem Shader (`shaders/radar_ppi.gdshader`)
- **Pruebas automatizadas:** xUnit (`Atc.Simulation.Tests`)
- **Desarrollo asistido por IA:** Google Antigravity

## Fuentes de datos y referencias aeronáuticas

Los datos incluidos en `data/airports/*.json` son aproximaciones curadas para simulación lúdica basadas en información pública de referencia:

- **OurAirports** (`davidmegginson/ourairports-data`) — Dominio Público (CC0) para referencias de pistas, elevaciones y radioayudas.
- **FAA CIFP / publicaciones públicas FAA** — Dominio Público (*Not for Navigation*) como referencia para `KSAN` y `KJFK`.
- **Publicaciones AIP / referencias generales OACI/FAA** — utilizadas únicamente como guía conceptual para modelar rutas, categorías de estela turbulenta, códigos de transpondedor y zonas de exclusión. No se redistribuyen cartas comerciales (Jeppesen, LIDO, Navigraph) ni PDFs protegidos.

## Descargo de responsabilidad

**SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL.**  
Este proyecto no está certificado, no constituye entrenamiento aeronáutico oficial y no debe utilizarse para planificar ni operar aeronaves reales.
