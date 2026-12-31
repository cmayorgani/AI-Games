# ATC — Documento de diseño del juego (v1.0.0)

**Estado:** v1.0.0 implementada en motor C# y consola Godot 4.5 .NET (pendiente verificación visual/exportación con Godot 4.5 .NET)  
**Plataforma objetivo:** Linux x86_64 y Windows 11 x86_64  
**Serie:** AI-Games Series v1.0.0  
**Genero:** simulación táctica 2D de control de tráfico aéreo con estética radar militar PPI

## 0. Alcance y seguridad

ATC v1.0.0 es un simulador realista de propósito lúdico y divulgativo: modela aeropuertos reales, rutas SID/STAR/IAP, física atmosférica simplificada, códigos de transpondedor, estela turbulenta, meteorología y zonas reales de exclusión. **No es un simulador certificado, ni material de entrenamiento, ni una herramienta para navegación o control operacional real.**

Todas las cartillas generadas por el juego incluyen la marca visible: `SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL`.

## 1. Visión y promesa

El jugador opera una **consola táctica PPI (estilo radar militar con barrido giratorio y persistencia de fósforo)** sobre aeropuertos reales de alta complejidad. Combina la precisión geométrica de *Endless ATC*, la estructura modular de rutas de *OpenScope* y la legibilidad visual de consolas **TRACON / STARS**.

**Promesa al jugador:** *“Lee el barrido, anticipa la energía y ordena un cielo real”*.

## 2. Pilares de diseño

1. **Radar PPI vivo:** separación real entre eco primario (*PSR / skin paint*) y simbología digital secundaria (*SSR/IFF*), con barrido giratorio, cono de persistencia de fósforo y línea táctica *Range-Bearing Line* (`RBL`).
2. **Aeropuertos, rutas y cartillas reales:** 5 aeropuertos icónicos (`KSAN`, `MMMX`, `SKBO`, `LEMD`, `KJFK`) con elevación, variación magnética, pistas, STARs, SIDs, aproximaciones ILS/LOC, MSA y cartillas vectoriales interactivas sincronizadas con el radar.
3. **Comportamiento aeronáutico creíble:** velocidad verdadera vs indicada (IAS/TAS), efecto *hot & high*, deriva de viento, tasas de viraje/ascenso/descenso por categoría de estela, acoplamiento descenso-frenado, regla de `250 KIAS` bajo `10,000 ft MSL`, cola de radio, *readback* retardado y errores ocasionales de colación.
4. **Incidentes y exclusiones reales:** códigos de transpondedor octales (`7700`, `7600`, `7500`, `1200`/`7000`, `2000`, `7400`, `7777`, `IDENT`, eco solo PSR) y volúmenes de exclusión 3D reales (`P`/`R`/`D`/`TFR`).
5. **Accesibilidad sin sacrificar autenticidad:** 3 paletas tácticas (`P31 Verde Militar`, `Ámbar Táctico`, `TRACON Azul Grafito`), doble codificación (forma + texto + color), *Movimiento Reducido* y operación completa con ratón y teclado.

## 3. Catálogo global de 13 aeropuertos reales (6 zonas)

Clasificados por **zona mundial, complejidad y cantidad de pistas físicas** (el más fácil y de 1 pista inicia seleccionado por defecto):

| Zona | OACI | Aeropuerto | Pistas físicas | Complejidad | Elevación |
|---|---|---|---:|---|---:|
| América Central | `MNMG` | Managua — Augusto C. Sandino | 1 | Nv. 1 · Fácil | 194 ft |
| Norteamérica | `KSAN` | San Diego International | 1 | Nv. 1 · Fácil | 17 ft |
| Europa | `EGKK` | Londres Gatwick | 1 | Nv. 2 · Media | 203 ft |
| Norteamérica | `MMMX` | Ciudad de México AICM | 2 | Nv. 2 · Media | 7,316 ft |
| Sudamérica | `SBGR` | São Paulo Guarulhos | 2 | Nv. 2 · Media | 2,461 ft |
| África y Medio Oriente | `FAOR` | Johannesburgo O. R. Tambo | 2 | Nv. 3 · Alta | 5,558 ft |
| África y Medio Oriente | `OMDB` | Dubái International | 2 | Nv. 3 · Alta | 62 ft |
| Sudamérica | `SKBO` | Bogotá El Dorado | 2 | Nv. 3 · Alta | 8,360 ft |
| Asia-Pacífico y Oceanía | `YSSY` | Sídney Kingsford Smith | 3 | Nv. 4 · Difícil | 21 ft |
| Europa | `LEMD` | Madrid-Barajas | 4 | Nv. 4 · Difícil | 2,000 ft |
| Asia-Pacífico y Oceanía | `RJTT` | Tokio Haneda | 4 | Nv. 4 · Difícil | 21 ft |
| Norteamérica | `KJFK` | Nueva York JFK | 4 | Nv. 5 · Experto | 13 ft |
| Europa | `EHAM` | Ámsterdam Schiphol | 6 | Nv. 5 · Experto | -11 ft |

## 4. Bucle principal de juego

1. **Vigilar el barrido PPI** (ecos primarios, digitales, meteorología y zonas de exclusión activas).
2. **Seleccionar vuelos** en el radar o en las tiras electrónicas (`EFS`) y consultar su cartilla `STAR`/`SID`/`IAP`/`AD`.
3. **Gestionar modos de navegación:** `LNAV` (sigue ruta real), `VECTORES` (rumbo magnético directo o *drag-to-vector*), `DCT` (directo a fix), `HOLD` (espera en hipódromo), `APP` (captura ILS/LOC) o `DESPEGAR` (salidas por SID).
4. **Respetar separación y envolvente:** alertas `CA` (conflicto horizontal/vertical y estela turbulenta OACI en final), `MSAW` (altitud bajo MSA) y `EXCLUSION` (intrusión 3D en zonas `P`/`R`/`D`/`TFR`).
5. **Resolver situaciones operacionales reales:** `7700` emergencia, `7600` pérdida de radio (NORDO / AVEF), `7500` interferencia ilícita silenciosa, intrusos `1200`/`7000`, drones `7400`, militares `7777`, tormentas convectivas, combustible mínimo y cambios de configuración de pista por viento.
6. **Evaluar resultado:** resumen estructurado de seguridad, llegadas/salidas completadas, *go-arounds*, violaciones y eventos críticos con semilla reproducible.

## 5. Modos de juego, flujo y apertura progresiva de pistas

- **Dificultad gobernada por el aeropuerto:** el selector inicia con el aeropuerto más fácil (`KSAN` Nv. 1 `Fácil`) y escala hasta `KJFK` Nv. 5 `Experto`.
- **Apertura progresiva de pistas:** cada sesión inicia desbloqueando **1 pista para aterrizajes** y **1 pista para despegues** (distintas en aeropuertos multi-pista como `MMMX`, `SKBO`, `LEMD` y `KJFK`). Al subir de oleada/dificultad se aperturan progresivamente las pistas adicionales.
- **Flujo de tráfico configurable:** `Ambos (Entrantes + Salientes)`, `Solo Entrantes` o `Solo Salientes`, seleccionable desde el menú y en caliente desde la barra superior.
- **Modos:**
  - **Tutorial:** foco en selección, vectores, descenso y captura `APP`.
  - **Oleadas:** progresión estructurada de tráfico, clima, incidentes y apertura de pistas.
  - **Infinito (Endless):** escalado dinámico continuo con semilla compartible y cambio opcional de configuración de pista.

## 6. Reglas clave de física y separación

- **Unidades reales:** coordenadas locales en Millas Náuticas (NM) proyectadas desde `(Lat, Lon)` reales con variación magnética del aeropuerto.
- **Velocidad:** `TAS = IAS × (1 + 0.02 × altitud_ft / 1000)`; desplazamiento real `NM/s = TAS / 3600`.
- **Regla de baja altitud:** límite `250 KIAS` bajo `10,000 ft MSL`.
- **Categorías de estela turbulenta OACI (final):**
  - `Super → H/M/L`: `6 / 7 / 8 NM`
  - `Heavy → H/M/L`: `4 / 5 / 6 NM`
  - `Medium → L`: `5 NM` (resto `3 NM`, vertical `1,000 ft`).
- **Aproximación y *Go-Around*:** para capturar `APP` se requiere alineación razonable ($\le 35^\circ$), altitud dentro de ventana y velocidad estabilizada; si la pista está ocupada o el avión llega desestabilizado, ejecuta *Go-Around* automático.
- **Zonas de exclusión 3D:** sobrevolar por encima del techo (`ceilingFeet`) o por debajo del piso (`floorFeet`) es válido; entrar al volumen dispara advertencia predictiva y luego violación.

## 7. Códigos de transpondedor (octal 0000–7777)

- `7700`: Emergencia general (*Mayday*) — prioridad absoluta.
- `7600`: Falla de comunicaciones (*NORDO*) — ignora radio y sigue ruta/altitud AVEF/MEA.
- `7500`: Interferencia ilícita / secuestro — alerta silenciosa y aislamiento del corredor.
- `1200` / `7000`: Tráfico VFR sin asignar (América / OACI).
- `2000`: IFR sin código discreto asignado.
- `7400`: UAS/dron con pérdida de enlace.
- `7777`: Interceptación / operación militar.
- **Solo PSR (sin Modo C):** eco primario sin altitud conocida (`ALT ???`); exige separación lateral completa.
- **`IDENT` (SPI):** pulso luminoso de identificación de 10 s en el barrido.

## 8. Accesibilidad

- Operación completa por mouse y teclado (`Tab`, `1–9`, `Espacio`, `C`, `+/-`, `Esc`).
- Doble codificación en todos los estados (símbolo + texto + color).
- 3 paletas de alto contraste (`>= 4.5:1` en textos operativos).
- Modo *Movimiento Reducido* (atenúa/congela el barrido y pulsos de alerta).
- Sin diálogos nativos bloqueantes del sistema operativo.
