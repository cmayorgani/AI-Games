# Submarine — Silencio en las Profundidades

**Versión:** 1.0.0  
**Serie:** AI-Games Series (#16)  
**Licencia:** [GNU GPL-3.0](LICENSE)

Simulador táctico 2D de guerra submarina con **acústica submarina real**, **termoclina**, **TMA (Target Motion Analysis)**, **clasificador acústico LOFAR/Demon**, **cavitación**, **gestión de presión/inundación/batería/O₂**, **torpedos rectos (WWII) y filoguiados (Moderno)**, **señuelos acústicos**, **cascada de sonar pasivo (*Waterfall*)** y **periscopio giratorio independiente** con lectura estadimétrica de distancia y AOB.

> **Aviso:** Solo simulación de entretenimiento · No apto para navegación ni operaciones reales.

## Contenido

- **4 clases reales de submarino:** `Tipo VIIC` (WWII), `Clase Gato` (WWII), `Tipo 212A` (AIP moderno), `Clase Los Angeles 688i` (nuclear moderno).
- **5 teatros reales:** Brecha GIUK, Estrecho de Gibraltar, Mar del Norte, Mar de Noruega / Ártico y Estrecho de Malaca.
- **3 modos:** Academia (3 ejercicios guiados), Misiones Tácticas (8 misiones) y Patrulla Libre.
- **Control híbrido:** botones tácticos + **Consola de Comandos de Puente por texto** (`/` o `Enter`).

## Comandos de Puente por Texto

| Comando | Alias / Sintaxis | Ejemplo |
|---|---|---|
| **Rumbo** | `R <0..360\|+d\|-d>`, `HDG`, `IZQ/L <d>`, `DER/D <d>` | `R 270`, `IZQ 30` |
| **Profundidad / Periscopio** | `P <m>`, `PROF <m>`, `SUP`, `PERI`, `BAJARPERI`, `VER <deg\|+d\|-d>`, `CRASH` | `P 140`, `PERI`, `VER +15` |
| **Velocidad** | `V <0..4\|ALTO\|1/3\|2/3\|EST\|FLANCO>`, `SPD` | `V 1/3`, `V FLANCO` |
| **Sigilo y sonar** | `SILENCIO`/`RIG`, `PING`/`SONAR`, `SNORKEL`, `BOMBAS`/`REPARAR` | `SILENCIO`, `PING` |
| **Armamento** | `FUEGO [tubo] [contacto\|rumbo]`, `SEÑUELO`/`DECOY`, `GUIAR <id> <rumbo> [prof]` | `FUEGO 1 E-01`, `SEÑUELO` |

## Compilar, probar y empaquetar

```bash
./scripts/build.sh test
./scripts/build.sh all
```

Consulta [CREDITS.md](CREDITS.md) para atribución y herramientas.
