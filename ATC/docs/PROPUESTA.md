# Propuesta y posicionamiento de ATC (v1.0.0)

**Fecha de actualización:** 26 de diciembre de 2026

## 1. Comparativa de referencias

| Referente | Fortaleza tomada para ATC |
|---|---|
| **Endless ATC** | Estado de *flow* geométrico, *drag-to-vector*, captura de aproximación/ILS y modo infinito escalable. |
| **OpenScope** | Estructura JSON modular de aeropuertos, fixes, SIDs, STARs y *videoMap* validados automáticamente. |
| **Mini Airways** | Legibilidad inmediata, contraste limpio, retroalimentación táctil y curva de tensión por oleadas. |
| **FAA STARS / TRACON** | Jerarquía estricta de capas, *Data Blocks* con *leader lines*, *J-Rings* y alertas `CA`/`MSAW`. |
| **Radar Militar PPI** | Barrido giratorio con persistencia de fósforo, separación **PSR vs SSR/IFF**, *Bullseye* y línea `RBL`. |

No se copian assets, código, PDFs comerciales (Jeppesen/LIDO/Navigraph) ni fraseología certificada.

## 2. Posicionamiento v1.0.0

**Categoría:** simulación táctica 2D de control de tráfico aéreo con estética radar militar PPI.  
**Promesa:** *“Lee el barrido, anticipa la energía y ordena un cielo real”*.

### Diferenciadores frente al prototipo inicial

- **De aeropuerto ficticio a 5 aeropuertos reales:** `KSAN`, `MMMX`, `SKBO`, `LEMD`, `KJFK`.
- **De rutas genéricas a procedimientos reales:** tramos `IF/TF/CF/VA/VM/HM` con restricciones de altitud y velocidad.
- **Cartillas vectoriales propias (EFB):** generadas desde el mismo JSON de simulación, con vista en planta, perfil vertical, círculo MSA y *hover-link* con el radar.
- **Realismo operacional:** códigos de transpondedor octales (`7700`, `7600`, `7500`, `1200`/`7000`, `2000`, `7400`, `7777`, `IDENT`, solo PSR), física IAS/TAS *hot & high*, estela turbulenta OACI, tormentas y zonas de exclusión 3D reales.
- **Transparencia y publicación:** marca `AI-Games Series v1.0.0`, pantalla de créditos/herramientas y builds excluidos de Git.

## 3. Curva de dificultad entre aeropuertos

1. **Nivel 1 — `KSAN` (San Diego):** 1 pista `09/27`, ideal para dominar vectores, ILS, `R-2503` y tráfico militar vecino.
2. **Nivel 2 — `MMMX` (Ciudad de México):** 2 paralelas a `7,316 ft`, efecto *hot & high*, `SMO`/`SLM`/`PLAZA`, Popocatépetl y zona prohibida Centro.
3. **Nivel 3 — `SKBO` (Bogotá):** 2 paralelas a `8,360 ft`, entorno andino, `SKR-45` y salidas de alto gradiente.
4. **Nivel 4 — `LEMD` (Madrid-Barajas):** 4 pistas independientes con cambio de configuración Norte ↔ Sur y `LEP-162`/`LEP-163`.
5. **Nivel 5 — `KJFK` (Nueva York):** pistas paralelas y cruzadas, aproximación `CANARSIE 13L`, TFR Manhattan/ONU y alta densidad internacional.

## 4. Fuentes de datos y licencias

- **OurAirports** (CC0 / Dominio Público): base global de pistas, elevaciones y radioayudas.
- **FAA CIFP** (Dominio Público, marcado *Not for Navigation*): referencia para procedimientos de EE. UU. (`KSAN`, `KJFK`).
- **eAIP públicos** (ENAIRE, SENEAM, Aerocivil): referencia conceptual para curar geometría propia en JSON sin redistribuir PDFs oficiales ni cartas comerciales.
