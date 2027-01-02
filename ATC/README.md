# ATC — Air Traffic Control

**Versión:** 1.0.0  
**Serie:** AI-Games Series

Simulador táctico 2D de control de tráfico aéreo con estética de **radar militar PPI** (barrido giratorio y persistencia de fósforo), **5 aeropuertos reales**, **rutas SID/STAR/IAP**, **cartillas vectoriales interactivas (EFB)**, **códigos de transpondedor reales** y **zonas de exclusión 3D**.

> **Aviso:** Solo simulación · No apto para navegación ni operación aeronáutica real.

## Características v1.0.0

- **Radar Militar PPI:** shader GLSL de barrido giratorio con persistencia de fósforo, separación real entre eco primario (**PSR**) y digital (**SSR/IFF**), línea táctica `RBL` (clic derecho), *J-Rings*, *leader lines* anti-solapamiento y 3 paletas (`P31 Verde Militar`, `Ámbar Táctico`, `TRACON Azul Grafito`).
- **13 Aeropuertos Reales en 6 zonas mundiales:** clasificados por zona, complejidad (`Nv. 1` a `Nv. 5`) y cantidad de pistas físicas (`1` a `6` pistas): `MNMG`, `KSAN`, `EGKK`, `MMMX`, `SBGR`, `FAOR`, `OMDB`, `SKBO`, `YSSY`, `LEMD`, `RJTT`, `KJFK` y `EHAM`, con **balizas VOR/VOR-DME/VORTAC reales (frecuencias MHz)**, **64 localizadores ILS** (frecuencia, categoría CAT I/II/III, marcadores `OM`/`MM`) y **52 espacios aéreos cercanos** (`CTR`, `TMA`/Clase B/C, aeropuertos adyacentes y zonas militares MOA).
- **Funciones tácticas v2.0:** temporizador RECAT-EU de estela turbulenta en pista + arcos tras `Heavy`/`Super`, secuencia **AMAN (`EAT`)**, avisos de viento de cola, aviso meteorológico en senda final ILS (`0–10 NM`), traspasos de sector (`CON`/`HO`), autocompletado `Tab` en consola, corrección interactiva de *readback* (`K` / botón), **Replay táctico de 60 s**, menú contextual con clic derecho corto, atajos rápidos tipo EuroScope (`Q/E/L/G/O/T/K`), alertas sonoras OACI diferenciadas y evaluación post-turno (**AAR** con nota `S–D`).
- **Tarjetas, accesibilidad y trazabilidad:** tarjetas blancas (salientes) y azules (entrantes) con modelo real de avión y panel maximizable al **50 %** (no redimensionable), traza histórica completa al seleccionar un vuelo, toggle **`Barrido: ON/OFF`** y zoom global **`100%–200%`** para baja visión.
- **Física y procedimientos reales:** conversión IAS→TAS (*hot & high*), deriva de viento, tasas de viraje/ascenso/descenso por categoría de estela (`L/M/H/S`), regla `250 KIAS` bajo `10,000 ft`, tramos `IF/TF/CF/VA/VM/HM`, captura ILS y *Go-Around* automático.
- **Transpondedor e incidentes:** `7700` emergencia, `7600` NORDO (AVEF/MEA), `7500` interferencia ilícita, `1200`/`7000` VFR, `2000` IFR, `7400` UAS/dron, `7777` militar, eco solo PSR sin Modo C, `IDENT`, tormentas convectivas, combustible mínimo y errores ocasionales de *readback*.
- **Visor de Cartillas EFB (`C`):** cartillas vectoriales `IAP`, `STAR`, `SID` y `AD` con *Briefing Strip*, *Plan View* (MSA 25 NM), *Profile View* (Cruz de Malta `✠`), modo Noche/Papel, *hover-link* y superposición en el radar.

## Consola de Comandos por Texto

Los botones manuales de altitud/rumbo/velocidad fueron reemplazados por una consola de comandos de texto (`/` o `Enter` para enfocar, `Tab` para autocompletar indicativos/fixes/VOR/pistas/comandos, `↑/↓` para historial, `Esc` para salir). El indicativo es opcional si hay un vuelo seleccionado y pueden encadenarse varios comandos en una misma línea (ej. `AUR104 H 270 A 6000 S 190`).

| Comando | Sintaxis / Alias | Ejemplo |
|---|---|---|
| **Altitud** | `A <ft>`, `ALT <ft>`, `FL<nnn>`, `CLIMB`, `DESC`, `C` | `A 6000`, `FL080`, `A 80` |
| **Rumbo** | `H <deg\|+d\|-d>`, `HDG`, `L <deg>`, `R <deg>` | `H 270`, `H +15`, `L 20` |
| **Velocidad** | `S <kt>`, `SPD <kt>`, `VEL <kt>` | `S 190` |
| **Directo a VOR/Fix** | `DCT <FIX>`, `D <FIX>`, `DIR <FIX>` (`D <num>` = descenso) | `DCT MGA`, `D 5000` |
| **Espera (Hold)** | `HOLD [FIX] [L\|R]` | `HOLD`, `HOLD MGA L` |
| **Aproximación ILS** | `ILS [RWY]`, `APP [RWY]` | `ILS`, `ILS 10` |
| **Despegue** | `DESP [RWY]`, `TO [RWY]`, `DEP [RWY]` | `DESP`, `TO 10` |
| **Go-Around** | `GA`, `GOAROUND` | `GA` |
| **Transpondedor / Ident** | `SQ <4-octales>`, `SQUAWK`, `ID`, `IDENT` | `SQ 2410`, `IDENT` |
| **Cancelar / Colación** | `CANCEL`/`CXL`, `FIX`/`CORREGIR`/`READBACK` | `CANCEL`, `FIX` |
| **Traspasos de sector** | `CON`/`CONTACT` (+50 pts, etiqueta `[CON]`), `HO`/`HANDOFF` (+100 pts, etiqueta `[HO]`) | `CON`, `HO` |
| **Configuración pistas** | `CFG <1..N>`, `CONFIG <1..N>` (global) | `CFG 2` |

## Documentación

- [Diseño del juego (GDD)](docs/GDD.md)
- [Especificación de interfaz](docs/INTERFAZ.md)
- [Arquitectura técnica](docs/ARQUITECTURA.md)
- [Propuesta y posicionamiento](docs/PROPUESTA.md)
- [Plan de trabajo](docs/PLAN_TRABAJO.md)
- [Checklist de verificación](docs/CHECKLIST.md)
- [Créditos, herramientas y fuentes](CREDITS.md)
- [Investigación sobre ATC](docs/research/INVESTIGACION_ATC.md)
- [Catálogo de skills](docs/SKILLS.md)

## Builds y pruebas

Los ejecutables nativos locales (`build/ATC-Linux.x86_64`, `build/ATC-Windows.exe`) están excluidos de Git mediante `.gitignore` y se distribuyen vía **GitHub Releases**. Consulta [build/README.md](build/README.md).

```bash
# Ejecutar pruebas unitarias y compilar C# + proyecto Godot en Release
./scripts/build.sh sim-only

# Exportar ejecutables nativos (requiere Godot 4.5 .NET / mono y plantillas 4.5.stable.mono)
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh linux
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh windows
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh all
```

## Tecnología y autoría

- **Godot 4.5 (.NET)** · **C# / .NET 8** · **xUnit** · **GLSL 2D** · **Google Antigravity**
- Consulta [CREDITS.md](CREDITS.md) para atribución completa y fuentes aeronáuticas.

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
