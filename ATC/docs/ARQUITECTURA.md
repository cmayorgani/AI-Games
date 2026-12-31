# ATC — Arquitectura y plan técnico (v1.0.0)

**Stack unificado:** **Godot 4.5 .NET** + **C# (.NET 8)** + **xUnit** + **GLSL 2D**.  
La duplicación previa en `Main.gd` queda retirada: la escena `Main.tscn` se enlaza directamente a `Main.cs` y toda la lógica de simulación vive en `src/Atc.Simulation/` sin dependencias de Godot.

## 1. Estructura real del proyecto v1.0.0

```text
ATC/
  project.godot                 # 1920x1080, canvas_items + expand, version 1.0.0
  export_presets.cfg            # Linux x86_64 y Windows x86_64 con metadata AI-Games
  Atc.sln                       # Solucion .NET (simulacion + pruebas)
  Atc.csproj                    # Proyecto Godot.NET.Sdk/4.5.0
  Main.tscn                     # Escena raiz Control -> Main.cs
  Main.cs                       # Orquestador UI/radar/carga de JSON via Godot.FileAccess
  CREDITS.md                    # Autoria, herramientas y fuentes aeronauticas
  README.md
  scripts/
    build.sh                    # sim-only (tests + Release C# + Godot C#) / linux / windows / all
  shaders/
    radar_ppi.gdshader          # Barrido giratorio PPI + persistencia de fosforo
  data/
    airports/
      ksan.json                 # San Diego
      mmmx.json                 # Ciudad de Mexico
      skbo.json                 # Bogota
      lemd.json                 # Madrid-Barajas
      kjfk.json                 # Nueva York JFK
  src/
    Atc.Simulation/             # Dominio puro determinista (net8.0, sin Godot)
      Vector2.cs
      GeoProjection.cs          # Lat/Lon <-> NM locales + variacion magnetica
      AirportModels.cs          # Esquema completo de aeropuertos, rutas, MSA y exclusiones
      AirportRepository.cs      # Carga JSON (string o disco)
      AirportValidator.cs       # Integridad geometrica y referencial
      AircraftPerformance.cs    # Envolvente L/M/H/S, IAS->TAS, hot & high
      Transponder.cs            # Codigos octales reales, Modo C, IDENT, PSR-only
      FlightState.cs
      FlightCommand.cs
      CommandResult.cs
      Flight.cs                 # Cinematica real, energia, LNAV/VECTORES/APP/HOLD/NORDO
      RadioChannel.cs           # Cola de frecuencia y readbacks
      WeatherCell.cs            # Celulas convectivas moviles
      ConflictSeverity.cs
      ConflictConfig.cs
      Conflict.cs
      SafetyAlerts.cs           # MSAW y alertas de zonas de exclusion 3D
      ConflictPredictor.cs      # Proyeccion discreta + estela turbulenta OACI + MSAW + zonas
      FixedStepSimulation.cs    # Reloj de paso fijo con cap de delta y escala 0.25x–8x
      AtcSession.cs             # Sesion completa: oleadas, trafico, incidentes, puntuacion
    Atc.Godot/                  # Capa de presentacion y UI Godot 4.5 .NET
      RadarTheme.cs             # Tokens semanticos (3 paletas + accesibilidad)
      RadarCanvas.cs            # Render PPI 5 capas, leader lines, drag-to-vector, RBL
      ChartViewerPanel.cs       # EFB vectorial (IAP / STAR / SID / AD + Profile View)
      ControlSidebar.cs         # Ficha seleccionada, comandos y tiras EFS
      RadioLogPanel.cs          # Cola/registro de radio interactivo
      TacticalAudio.cs          # Tonos tacticos procedurales silenciables
      ScreenStackOverlays.cs    # Inicio, Pausa/Ajustes, Creditos y Resumen con Focus Trap
  tests/
    Atc.Simulation.Tests/       # Pruebas unitarias y de integridad (xUnit)
      FlightTests.cs
      GeoAndAirportTests.cs
      ProcedureAndApproachTests.cs
      ConflictPredictorTests.cs
      TransponderAndSessionTests.cs
  docs/
    GDD.md
    INTERFAZ.md
    ARQUITECTURA.md
    PROPUESTA.md
    PLAN_TRABAJO.md
    CHECKLIST.md
    SKILLS.md
    research/INVESTIGACION_ATC.md
```

## 2. Convenciones matemáticas y geodésicas

- **Origen local:** punto de referencia del aeropuerto `(refLat, refLon)` → `(0, 0) NM`.
- **Ejes del radar:** `+X` = Este (NM), `-Y` = Norte (NM) — compatible con Godot 2D (`+Y` hacia abajo).
- **Proyección tangente local:**
  - `xNm = (lon - refLon) * 60 * cos(refLat)`
  - `yNm = -(lat - refLat) * 60`
- **Variación magnética:** `headingTrue = headingMag + magneticVariation` (positivo Este, negativo Oeste).
- **Velocidad (bug histórico corregido):** antes se multiplicaba `knots * (1/3600) * 0.539956803` (doble conversión errónea). Ahora:
  - `TAS = IAS * (1.0 + 0.02 * (altitudeFeet / 1000.0))`
  - `distanceNm = (TAS / 3600.0) * stepSeconds`

## 3. Subconjunto práctico de ARINC 424

6 tipos de tramo (*legs*) cubren ~95 % de las operaciones de sector terminal:

| Leg | Nombre | Comportamiento |
|---|---|---|
| `IF` | Initial Fix | Punto inicial del procedimiento. |
| `TF` | Track to Fix | Derrota directa corregida por viento entre fixes. |
| `CF` | Course to Fix | Interceptación de curso magnético hacia fix (localizador/final). |
| `VA` | Heading to Altitude | Mantiene rumbo hasta cruzar altitud objetivo (salidas SID). |
| `VM` | Heading to Manual | Mantiene rumbo esperando vectores radar. |
| `HM` | Hold to Manual | Circuito de espera en hipódromo hasta autorización de salida. |

## 4. Pipeline de carga en exportación `.pck`

En Godot exportado, los archivos de `data/airports/*.json` se leen mediante `Godot.FileAccess.GetFileAsString("res://data/airports/<icao>.json")` y se deserializan con `AirportRepository.LoadFromJson(json)`. El mismo repositorio permite carga desde disco (`LoadFromDirectory`) para pruebas unitarias en `Atc.Simulation.Tests` sin depender del motor.

## 5. Estrategia de pruebas y build

- **Verificación automatizable (`./scripts/build.sh sim-only`):**
  1. `dotnet test Atc.sln` — ejecuta toda la suite xUnit (geodesia, 5 aeropuertos, física, rutas, conflictos, estela, transpondedores, sesiones deterministas).
  2. `dotnet build Atc.sln -c Release` — valida compilación limpia de simulación y pruebas.
  3. `dotnet build Atc.csproj -c Release` — valida compilación limpia de toda la capa Godot C# (`RadarCanvas`, `ChartViewerPanel`, `Main.cs`, etc.) con 0 advertencias y 0 errores.
- **Exportación nativa (`linux`, `windows`, `all`):** requiere **Godot 4.5 .NET (mono)** y plantillas `4.5.stable.mono`. Los binarios generados en `build/` permanecen excluidos de Git (`.gitignore`) y se distribuyen vía **GitHub Releases**.
