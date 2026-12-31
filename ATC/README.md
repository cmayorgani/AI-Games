# ATC — Air Traffic Control

**Versión:** 1.0.0  
**Serie:** AI-Games Series

Simulador táctico 2D de control de tráfico aéreo con estética de **radar militar PPI** (barrido giratorio y persistencia de fósforo), **5 aeropuertos reales**, **rutas SID/STAR/IAP**, **cartillas vectoriales interactivas (EFB)**, **códigos de transpondedor reales** y **zonas de exclusión 3D**.

> **Aviso:** Solo simulación · No apto para navegación ni operación aeronáutica real.

## Características v1.0.0

- **Radar Militar PPI:** shader GLSL de barrido giratorio con persistencia de fósforo, separación real entre eco primario (**PSR**) y digital (**SSR/IFF**), línea táctica `RBL` (clic derecho), *J-Rings*, *leader lines* anti-solapamiento y 3 paletas (`P31 Verde Militar`, `Ámbar Táctico`, `TRACON Azul Grafito`).
- **13 Aeropuertos Reales en 6 zonas mundiales:** clasificados por zona, complejidad (`Nv. 1` a `Nv. 5`) y cantidad de pistas físicas (`1` a `6` pistas): `MNMG`, `KSAN`, `EGKK`, `MMMX`, `SBGR`, `FAOR`, `OMDB`, `SKBO`, `YSSY`, `LEMD`, `RJTT`, `KJFK` y `EHAM`.
- **Tarjetas, accesibilidad y trazabilidad:** tarjetas blancas (salientes) y azules (entrantes) con modelo real de avión y panel maximizable al **50 %** (no redimensionable), traza histórica completa al seleccionar un vuelo, toggle **`Barrido: ON/OFF`** y zoom global **`100%–200%`** para baja visión.
- **Física y procedimientos reales:** conversión IAS→TAS (*hot & high*), deriva de viento, tasas de viraje/ascenso/descenso por categoría de estela (`L/M/H/S`), regla `250 KIAS` bajo `10,000 ft`, tramos `IF/TF/CF/VA/VM/HM`, captura ILS y *Go-Around* automático.
- **Transpondedor e incidentes:** `7700` emergencia, `7600` NORDO (AVEF/MEA), `7500` interferencia ilícita, `1200`/`7000` VFR, `2000` IFR, `7400` UAS/dron, `7777` militar, eco solo PSR sin Modo C, `IDENT`, tormentas convectivas, combustible mínimo y errores ocasionales de *readback*.
- **Visor de Cartillas EFB (`C`):** cartillas vectoriales `IAP`, `STAR`, `SID` y `AD` con *Briefing Strip*, *Plan View* (MSA 25 NM), *Profile View* (Cruz de Malta `✠`), modo Noche/Papel, *hover-link* y superposición en el radar.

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
