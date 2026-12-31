# Plan de Trabajo — ATC v1.0.0

**Fecha:** 26 de diciembre de 2026  
**Objetivo:** consolidar documentación, motor aeronáutico real C# .NET 8, catálogo de 5 aeropuertos reales, consola militar PPI + cartillas vectoriales EFB en Godot 4.5 .NET, y verificación integral lista para publicación en GitHub.

## Fases y entregables

| Fase | Nombre | Entregables principales | Criterio de cierre |
|---|---|---|---|
| **A** | Documentación base y gestión | `GDD.md`, `INTERFAZ.md`, `ARQUITECTURA.md`, `PROPUESTA.md`, `PLAN_TRABAJO.md`, `CHECKLIST.md`, `CREDITS.md`, `README.md` | Enlaces consistentes, alcance v1.0.0 y descargo de solo simulación. |
| **B** | Catálogo de 5 aeropuertos reales | `data/airports/{ksan,mmmx,skbo,lemd,kjfk}.json` | Validación automática sin fixes huérfanos, pistas coherentes, MSA 360° y zonas 3D válidas. |
| **C** | Motor aeronáutico real (`Atc.Simulation`) | Geodesia, física IAS/TAS, procedimientos `IF/TF/CF/VA/VM/HM`, `Flight`, `Transponder`, `RadioChannel`, `WeatherCell`, `ConflictPredictor` (estela/MSAW/exclusiones), `AtcSession` | Bug `0.5399568` eliminado; compilación `Release` 0 errores / 0 advertencias. |
| **D** | Suite de pruebas xUnit | `FlightTests`, `GeoAndAirportTests`, `ProcedureAndApproachTests`, `ConflictPredictorTests`, `TransponderAndSessionTests` | 100 % de pruebas en verde (`dotnet test Atc.sln`). |
| **E** | Consola Godot 4.5 .NET (PPI + Cartillas) | Retiro de `Main.gd`, `shaders/radar_ppi.gdshader`, `RadarTheme`, `RadarCanvas`, `ChartViewerPanel`, `ControlSidebar`, `RadioLogPanel`, `TacticalAudio`, `ScreenStackOverlays`, `Main.cs` | `dotnet build Atc.csproj -c Release` con 0 errores / 0 advertencias. |
| **F** | Verificación y cierre | `./scripts/build.sh sim-only`, actualización de `docs/CHECKLIST.md` | Reporte verificado separando pruebas automáticas de validación visual/exportación pendiente con Godot 4.5 .NET. |

## Comandos de verificación

```bash
# Sintaxis del script de build
bash -n scripts/build.sh

# Pruebas unitarias + build Release de simulacion y proyecto Godot C#
./scripts/build.sh sim-only

# Exportacion nativa (requiere Godot 4.5 .NET / mono y plantillas 4.5.stable.mono)
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh all
```

## Riesgos conocidos y mitigación

1. **Binario Godot 4.5 .NET ausente en entorno actual:** las plantillas locales (`4.5.stable`) no garantizan exportación mono. Se valida `Atc.csproj` con `Godot.NET.Sdk/4.5.0` y se documenta claramente la exportación nativa pendiente en `CHECKLIST.md`.
2. **Carga de recursos dentro de `.pck` exportado:** la UI carga los JSON con `Godot.FileAccess.GetFileAsString("res://data/airports/<icao>.json")`.
3. **Coherencia geométrica de aeropuertos:** `AirportValidator` falla las pruebas si algún procedimiento referencia un fix inexistente o deja sectores MSA sin cubrir.
