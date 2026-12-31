# Checklist de Verificación — ATC v1.0.0

> Leyenda: `[x]` verificado en esta sesión · `[ ]` pendiente de verificación visual/exportación en equipo con Godot 4.5 .NET o dato del autor.

## 1. Documentación y publicación GitHub
- [x] `docs/GDD.md`, `docs/INTERFAZ.md`, `docs/ARQUITECTURA.md` y `docs/PROPUESTA.md` actualizados a v1.0.0
- [x] `docs/PLAN_TRABAJO.md` y `docs/CHECKLIST.md` creados y enlazados desde `README.md`
- [x] `CREDITS.md` creado con autoría, herramientas y fuentes aeronáuticas
- [x] `.gitignore` excluye `build/*` (conservando `build/README.md`), `.godot/`, `bin/`, `obj/` y binarios
- [x] Rellenar nombre/@usuario definitivo de GitHub y licencia en `CREDITS.md` y `AI-Games/README.md`

## 2. Geodesia y catálogo de 5 aeropuertos reales
- [x] `GeoProjection` convierte `(Lat, Lon)` ↔ NM locales y aplica variación magnética
- [x] `ksan.json` (San Diego) válido vía `AirportValidator`
- [x] `mmmx.json` (Ciudad de México) válido vía `AirportValidator`
- [x] `skbo.json` (Bogotá) válido vía `AirportValidator`
- [x] `lemd.json` (Madrid-Barajas) válido vía `AirportValidator`
- [x] `kjfk.json` (Nueva York JFK) válido vía `AirportValidator`
- [x] Los 5 aeropuertos cubren MSA `0°–360°`, pistas/ILS y zonas reales de exclusión (`P/R/D/TFR`)

## 3. Física, procedimientos y motor aeronáutico
- [x] Bug de velocidad (`0.5399568`) corregido a `TAS / 3600.0` NM/s
- [x] Conversión IAS → TAS según altitud (*hot & high* en `MMMX` y `SKBO`)
- [x] Viraje, ascenso/descenso y aceleración graduales por categoría (`Light/Medium/Heavy/Super`)
- [x] Regla automática `250 KIAS` bajo `10,000 ft MSL`
- [x] Deriva de viento en `Vectors` y compensación de derrota en `LNAV`/`ILS`
- [x] Rechazo explícito con motivo cuando una instrucción viola envolvente
- [x] Tramos `IF`, `TF`, `CF`, `VA`, `VM`, `HM` ejecutables y probados
- [x] Captura ILS válida y *Go-Around* automático por desestabilización o pista ocupada
- [x] Consumo de combustible (`MINIMUM FUEL` → `7700`)

## 4. Transpondedor, conflictos e incidentes
- [x] Validación octal 4 dígitos (`0–7`) y códigos `7700`, `7600`, `7500`, `1200`/`7000`, `2000`, `7400`, `7777`
- [x] Comportamiento NORDO (`7600`) ignora radio y sigue ruta/altitud AVEF/MEA
- [x] Blanco `PsrOnly` sin Modo C (sin altitud conocida)
- [x] Pulso `IDENT` (SPI)
- [x] Predicción de conflictos discreta sobre cinemática real (no solo línea recta)
- [x] Separación de estela turbulenta OACI en final (`Super/Heavy/Medium/Light`, horizontal en senda)
- [x] Alertas `MSAW` (bajo MSA) y `EXCLUSION` 3D (sobrevuelo legal sobre techo vs violación dentro de banda)
- [x] Cola de frecuencia de radio y errores ocasionales de *readback*
- [x] Determinismo reproducible por semilla en `AtcSession`

## 5. Consola Godot 4.5 .NET, Radar Militar PPI y Cartillas EFB
- [x] `Main.gd` eliminado; `Main.tscn` conectado directamente a `Main.cs`
- [x] `project.godot` configurado a `1920x1080`, `canvas_items`, `expand`, `1.0.0`
- [x] Shader `shaders/radar_ppi.gdshader` creado (barrido giratorio + persistencia de fósforo)
- [x] `RadarCanvas` con 5 capas, 3 paletas, *leader lines* anti-solapamiento, *drag-to-vector*, `RBL` clic derecho y alertas multimodales
- [x] `ChartViewerPanel` con `IAP`/`STAR`/`SID`/`AD`, *Profile View* (Cruz de Malta `✠`), MSA 25 NM, *hover-link* y *overlay*
- [x] `ScreenStackOverlays` con Inicio, Pausa/Ajustes, Créditos y Resumen con trampa de foco
- [x] Tarjetas apiladas completas: **blancas** para salientes, **azules** para entrantes
- [x] Aeropuerto centrado (ARP `0,0 NM`), apertura progresiva (1 ARR + 1 DEP al inicio), flujo configurable (`Ambos` / `Solo Entrantes` / `Solo Salientes`) y aeropuerto más fácil por defecto (`KSAN`)
- [x] Zoom global de pantalla para baja visión (`100%–200%`) con botones **`A-` / `Zoom %` / `A+`**, atajos `Ctrl++ / Ctrl+- / Ctrl+0`, barra `HFlowContainer`, modales con scroll y persistencia en `user://atc_settings.cfg`
- [x] Catálogo global ampliado a **13 aeropuertos reales en 6 zonas** (`1` a `6` pistas físicas), ordenados y filtrables por zona, complejidad y pistas
- [x] Botón **`Barrido: ON/OFF`** del radar, **recorrido completo (`PathHistory`)** del avión seleccionado, **modelo real de aeronave** en cada tarjeta y panel de tarjetas no redimensionable con botón **`⤢ 50%` / `⤡ Normal`**
- [x] Zoom exclusivo del radar con rueda (`0.45x–6.0x`) + doble clic para regresar a `1.0x`, y popup flotante al **≥ 200 %** al pasar el ratón por cualquier tarjeta sin alterar ningún zoom
- [x] Círculo punteado giratorio de alto contraste (respetando *Movimiento Reducido*) alrededor del avión seleccionado al hacer clic en radar o tarjeta (incluye salidas listas en cabecera)
- [x] Borde punteado animado en la tarjeta de vuelo seleccionada (sincronizado con radar y respetando *Movimiento Reducido*)
- [x] Botón **`Instrucciones (?)`** (barra superior, menú principal y ajustes) y atajo **`F1`** con popup desplazable que reúne todas las instrucciones del juego
- [x] `Atc.csproj` compila en `Release` con 0 advertencias y 0 errores
- [x] Exportación nativa Linux x86_64 (`build/linux/ATC-Linux.x86_64` + `data_Atc_linuxbsd_x86_64/`) y Windows 11 x86_64 (`build/windows/ATC-Windows.exe` + `data_Atc_windows_x86_64/`) con Godot 4.5 .NET (`4.5.stable.mono`)
- [x] Instaladores generados: `build/installers/atc_1.0.0_amd64.deb` y `build/installers/ATC-Windows-1.0.0-x64.zip` (+ `packaging/windows/atc-setup.iss` para Inno Setup 6)
- [x] Smoke test Linux `--headless --quit` superado con código 0 y cero errores de carga
- [ ] Verificación visual interactiva en Godot 4.5 .NET a `1366x768` y `1920x1080`
- [ ] Verificación de recorrido completo solo con teclado (`Tab`, `1–9`, `Espacio`, `C`, `Esc`)
- [ ] Publicar ejecutables/instaladores (`atc_1.0.0_amd64.deb`, `ATC-Setup-Windows-1.0.0.exe` / `.zip`) en **GitHub Releases**

## Evidencia de verificación (26 de diciembre de 2026)
- `dotnet test Atc.sln`: **40 superadas, 0 fallidas, 0 omitidas**.
- `dotnet build Atc.sln -c Release`: **0 advertencias, 0 errores**.
- `dotnet build Atc.csproj -c Release`: **0 advertencias, 0 errores**.
- `bash -n scripts/build.sh`: sin errores de sintaxis.
