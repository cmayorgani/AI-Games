# ATC — Especificación de interfaz (v1.0.0)

**Objetivo:** consola táctica de radar militar PPI desktop-first para Linux y Windows 11, legible bajo alta densidad y completamente operable con mouse y teclado.

## 1. Ventana y escalado responsive

- Resolución de referencia: **1920×1080** (`viewport_width=1920`, `viewport_height=1080`).
- Soporte mínimo: **1366×768**.
- Godot 4.5: `window/stretch/mode="canvas_items"`, `window/stretch/aspect="expand"`.
- Distribución construida con `Control` containers y anclajes (`VBoxContainer`, `HSplitContainer`, `MarginContainer`, `ScrollContainer`); cero coordenadas fijas de ventana.

```text
┌───────────────────────────────────────────────────────────────────────────────┐
│ [ATC v1.0.0 · OACI] [PISTA · VIENTO] [MODO/OLEADA · RELOJ] [||] [1x-8x] [PTS] │
│                     [Cartillas (C)] [Paleta] [J-Rings] [Ajustes] [Créditos]   │
├──────────────────────────────────────────────────────┬────────────────────────┤
│ ▲ BANNER ALERTAS ACTIVAS (CA / MSAW / EXCL / SQUAWK) │ VUELO SELECCIONADO     │
│                                                      │ Callsign · Wake · Sqwk │
│            RADAR TÁCTICO MILITAR PPI                 │ Estado · Modo · Fuel   │
│  • Barrido giratorio + persistencia fósforo (GLSL)   │ HDG / ALT / SPD        │
│  • Ecos PSR vs simbología digital SSR/IFF            │ [APP][HOLD][DCT][G/A]  │
│  • Pistas + cono ILS + puertas de altitud            │ [DESPEGAR][IDENT][X]   │
│  • Zonas exclusión P/R/D/TFR rayadas                 ├────────────────────────┤
│  • Tormentas iluminadas por el haz                   │ TIRAS DE VUELO (EFS)   │
│  • Arrastrar avión = vector | Der. arrastrar = RBL   │  ▸ AUR401  120↓060 M   │
│  [Zoom +/-] [Centrar] [Barrido] [Overlay]            │  ▸ NOVA17  120=    H   │
├──────────────────────────────────────────────────────┴────────────────────────┤
│ RADIO LOG (cola de frecuencia · resaltado de errores de readback)             │
└───────────────────────────────────────────────────────────────────────────────┘
```

El **Visor de Cartillas EFB** (`C`) se abre como panel acoplable lateral/superpuesto no bloqueante con pestañas `IAP | STAR | SID | AD`, sin tapar el banner superior de alertas críticas.

### Tarjetas de vuelo apiladas (Sidebar)
- **Todos los vuelos activos** se apilan en el `ScrollContainer` de tarjetas (sin límite fijo), con selector rápido por clic o teclas `1–9`.
- Cada tarjeta muestra el **modelo real del avión** (p. ej. `Airbus A320`, `Boeing 737-800`, `Boeing 787-9 Dreamliner`, `Airbus A380-800`, `Embraer E190`, `Cessna 172 Skyhawk`).
- **Tarjetas azules** (`#1D4ED8`, texto blanco): vuelos **entrantes** (`ENTRANTE`).
- **Tarjetas blancas** (`#F8FAFC`, texto oscuro `#0F172A`): vuelos **salientes** (`SALIENTE`).
- **Popup de ficha al 200 % al pasar el ratón:** al colocar el cursor sobre cualquier tarjeta aparece una vista ampliada (tipografía `22–28 px`) con los datos en vivo de esa ficha, sin modificar ningún zoom global ni del radar.
- **Zoom exclusivo del radar:** la rueda del ratón dentro del radar acerca/aleja únicamente el radar (`0.45x–6.0x`); **doble clic** dentro del radar regresa a `1.0x` centrado.
- **Indicador de selección:** al hacer clic en un avión o en su tarjeta, el blanco seleccionado se resalta con un **círculo punteado giratorio** con 4 muescas cardinales y la tarjeta seleccionada muestra un **borde punteado animado** del mismo color de acento (ambos quedan estáticos si *Movimiento Reducido* está activo), además de un borde reforzado en su *Data Block*.
- **Panel no redimensionable con botón `⤢ 50%` / `⤡ Normal`:** al maximizar ocupa exactamente el **50 % del ancho de pantalla** en 2 columnas; al minimizar vuelve al tamaño fijo por defecto.
- **Emergencias (`7700`/`7600`/`7500`):** borde rojo grueso y etiqueta textual prioritaria.
- **Aeropuerto centrado y ruta histórica:** el ARP `(0,0) NM` y el código OACI se dibujan en el centro del PPI; al seleccionar un vuelo se dibuja su **recorrido completo (`PathHistory`)** desde su punto de entrada o despegue.
- **Barra superior:** incluye selector de aeropuerto (`Nv. · Pistas · OACI`), flujo (`Ambos` / `Solo Entr.` / `Solo Sal.`), toggle **`Barrido: ON/OFF`**, botón **`Instrucciones (?)` (`F1`)** y zoom global **`A- / Zoom % / A+`**.

## 2. Capas del radar militar PPI

1. **Capa 0 — Fondo y carta (bajo contraste):** anillos de rango etiquetados en NM, escala acimutal `000°–359°`, contorno de sector, costas/relieve (`videoMap`), ejes de pista, cono ILS con puertas de altitud y waypoints (`VOR`/`NDB`/`FIX`).
2. **Capa 1 — Barrido PPI (shader `shaders/radar_ppi.gdshader`):** brazo giratorio con degradado exponencial de fósforo (4–6 s por revolución), intensidad regulable y congelamiento opcional en *Movimiento Reducido*.
3. **Capa 2 — Ecos primarios, exclusiones y meteorología:**
   - Zonas de exclusión `P` (rojo rayado), `R` (ámbar discontinuo), `D`/`TFR` (naranja punteado) con etiqueta `id` y banda `piso–techo`.
   - Células meteorológicas (`Ligera`/`Moderada`/`Severa`) cuya luminosidad responde al paso del haz.
   - *History dots* (hasta 6 posiciones previas) con decaimiento por persistencia de barrido.
4. **Capa 3 — Blancos SSR/IFF y Data Blocks:**
   - Símbolo direccional por tipo (llegada chevron sólido, salida rombo hueco, VFR triángulo, militar `7777` doble diamante, UAS `7400` cuadrado punteado, emergencia doble contorno, solo PSR eco crudo verde).
   - **Data Block de 3 líneas con tipografía tabular monoespaciada** y *leader line* con reubicación anti-solapamiento en 8 cuadrantes:
     ```text
     AUR401 [M] 2341
     120↓060  240
     ILS05R   LNAV
     ```
   - Para `PsrOnly` (sin Modo C): `UNKN [PSR]` / `ALT ???`.
5. **Capa 4 — Herramientas tácticas y alertas multimodales:**
   - *J-Ring* de separación alrededor del vuelo seleccionado (o global).
   - Línea `RBL` (*Range-Bearing Line*) arrastrando con botón derecho: muestra rumbo magnético y distancia exacta en NM.
   - Previsualización *What-If* al arrastrar rumbo desde un avión (y soltar sobre fix = `DCT`).
   - Alertas `CA`, `MSAW` y `EXCLUSION` con icono + etiqueta textual + contorno diferenciado (no solo color).

## 3. Paletas tácticas centralizadas (`RadarTheme.cs`)

| Token | Militar P31 (defecto) | Ámbar Táctico | TRACON Azul Grafito |
|---|---|---|---|
| Fondo radar | `#040D07` | `#0F0A04` | `#0B111A` |
| Superficie UI | `#07140C` | `#171007` | `#111827` |
| Fósforo / normal | `#4ADE80` | `#FBBF24` | `#9BE7D0` |
| Selección | `#22D3EE` | `#FDE68A` | `#38BDF8` |
| Atención | `#FACC15` | `#F97316` | `#F59E0B` |
| Crítico | `#EF4444` | `#EF4444` | `#EF4444` |

## 4. Visor de Cartillas EFB (`ChartViewerPanel.cs`)

- Pestañas: **`IAP`** (Aproximación ILS/LOC), **`STAR`** (Llegadas), **`SID`** (Salidas), **`AD`** (Diagrama de Aeropuerto y configuraciones).
- **Briefing Strip:** OACI, procedimiento, identificador/frecuencia localizador, curso magnético, `DA/HAT`, elevación, `TA/TL` y resumen de frustrada.
- **Plan View:** pistas, ejes, fixes con nombres/restricciones, circuitos de espera, zonas de exclusión y **círculo MSA (25 NM)** por sectores.
- **Profile View (en `IAP`):** corte vertical desde `IAF` hasta umbral, Cruz de Malta en `FAF`, senda de planeo, barras de restricción (`At`, `AtOrAbove`, `AtOrBelow`) y frustrada punteada.
- Conmutador **Modo Noche / Papel Claro**, **Hover-Link** (resalta fixes en el radar) y **Superponer en Radar** (`Overlay`).
- Marca permanente: `SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL`.

## 5. Pila de pantallas (Screen Stack)

Todas las superposiciones usan trampa de foco y mouse (`FocusBehaviorRecursive` / `MouseBehaviorRecursive` de Godot 4.5):

1. **Inicio:** selección de los 13 aeropuertos reales (filtrables por 6 zonas), flujo, modo (`Tutorial`/`Oleadas`/`Infinito`), semilla editable, botón `Iniciar`, `Instrucciones (F1)`, `Créditos` y pie `AI-Games Series v1.0.0 · Godot 4.5 .NET · C# .NET 8 · Google Antigravity`.
2. **Juego:** consola PPI completa.
3. **Pausa / Ajustes:** paleta, intensidad de barrido, *Movimiento Reducido*, audio, `Instrucciones del Juego (F1)`, reinicio y menú.
4. **Instrucciones (`F1` / `Instrucciones (?)`):** modal desplazable con guía completa del juego (objetivo, tarjetas, controles del radar, comandos, squawks, alertas, accesibilidad y atajos).
5. **Créditos y Herramientas:** autoría, repositorio GitHub, stack tecnológico, herramientas de IA y fuentes de datos aeronáuticos.
6. **Resumen Post-Partida:** puntuación, desglose de seguridad/flujo/eficiencia, eventos registrados y repetir semilla.

## 6. Atajos de teclado y zoom para baja visión

- **Zoom global de pantalla (`100%–200%`):** botones **`A-` / `Zoom 100%` / `A+`** en el Menú Principal, en la barra superior (`HFlowContainer`) y en Ajustes, con guardado automático en `user://atc_settings.cfg`.
- `Ctrl + +` / `Ctrl + -` / `Ctrl + 0`: aumentar, reducir o restablecer zoom global de pantalla.
- `Tab` / `Shift+Tab`: ciclar vuelos activos.
- `1–9`: seleccionar por índice de tarjeta.
- `Espacio`: pausar/reanudar.
- `+` / `-` (sin Ctrl): cambiar velocidad de reloj (`1x`, `2x`, `4x`, `8x`).
- `C`: abrir/cerrar Visor de Cartillas.
- `F1`: abrir/cerrar popup de Instrucciones completas del juego.
- `J`: alternar *J-Rings*.
- `Esc`: cerrar modal superior o abrir Pausa/Ajustes.
- `R`: centrar vista del radar.
