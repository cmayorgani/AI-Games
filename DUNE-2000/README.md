# Dune 2000 — Guerra por la Especia

Clon fiel, legible y accesible del clásico RTS de Westwood Studios (1998), desarrollado en **Godot 4.5 .NET / C# .NET 8 / xUnit** como **AI-Games Series #19**.

- **Autor:** Carlos Mayorga Hernández (`@cmayorgani`)
- **Licencia:** GNU GPL-3.0 (ver [`LICENSE`](LICENSE))
- **Versión:** `1.0.0`

## Características principales

- **3 Grandes Casas:** Atreides, Harkonnen y Ordos con unidades únicas, árboles tecnológicos y superarmas de Palacio.
- **20 mapas grandes curados (`80×60` a `104×76`):** desde *Cuenca de Arrakeen* y *Dunas Gemelas* hasta *Depresión Polar*, *Cruce de Shai-Hulud* y *Gran Cuenca Imperial*, con generación determinista, pasos de acantilado, islas de expansión y grandes cuencas de especia.
- **Modos de juego:** Escaramuza configurable (Casa, Casa enemiga, mapa y 3 dificultades: *Iniciado*, *Comandante*, *Emperador*) y **Campaña de Arrakis** (6 misiones encadenadas con guardado JSON).
- **Mecánicas clásicas:** losas de hormigón (100 % HP vs 50 % HP + erosión en roca pelada), energía eólica con apagón de radar por déficit, refinerías con cosechadora gratuita, silos de especia, rescate automático con Carryall, floraciones de especia y el **gusano de arena Shai-Hulud**.
- **Accesibilidad:** 3 paletas (*Dunas de Arrakis*, *Táctico Nocturno*, *Alto Contraste*), escala de interfaz global `100 %–200 %`, opción de movimiento reducido, silencio de audio, ayuda contextual y asesor táctico integrado.

## Controles

| Acción | Control |
| --- | --- |
| Seleccionar unidad o edificio | Clic izquierdo |
| Selección múltiple por caja | Arrastrar clic izquierdo |
| Orden inteligente (mover / atacar / cosechar / capturar / sabotear) | Clic derecho |
| Colocar edificio / lanzar superarma | Clic izquierdo en el campo de batalla |
| Cancelar colocación / selección | Clic derecho o `Esc` |
| Desplazar cámara | `WASD`, Flechas, arrastre botón central o clic en minimapa |
| Zoom de cámara | Rueda del ratón (`0.7×–2.2×`) |
| Atajos rápidos | `H` (centrar base), `K` (detener), `E` (desplegar MCV), `X` (autodestruir Devastator), `P` (pausa), `F1` (ayuda) |

## Grandes Casas

| Casa | Color | Unidad Especial (Ix) | Unidades / Apoyo de Casa | Superarma de Palacio |
| --- | --- | --- | --- | --- |
| **Atreides** | Azul (`#2563EB`) | **Sonic Tank** (haz sónico penetrante con fuego amigo real) | **Fremen** (infantería sigilosa) + **Ornithopter Airstrike** | **Fremen Squad** (despliegue de 3 Fremen veteranos) |
| **Harkonnen** | Rojo (`#DC2626`) | **Devastator Tank** (doble plasma + autodestrucción manual/crítica de área) | Blindaje pesado | **Death Hand Missile** (misil balístico de largo alcance con dispersión real) |
| **Ordos** | Verde (`#16A34A`) | **Deviator** (gas nervioso que convierte temporalmente vehículos enemigos) | **Stealth Raider** (explorador rápido sigiloso) | **Saboteur** (infiltra y destruye un edificio enemigo al instante) |

## Edificios

| Edificio | Tamaño | Energía | Función |
| --- | --- | --- | --- |
| **Construction Yard** | 3×2 | +20 | Centro de construcción (o despliegue de `MCV`) |
| **Concrete Slab** | 2×2 | 0 | Losas sobre roca: evita el 50 % de HP inicial y la erosión |
| **Wind Trap** | 2×2 | +100 | Generación eólica (daños reducen su salida) |
| **Refinery** | 3×2 | -40 | Almacena +1000 Solaris y entrega una `Harvester` gratis |
| **Spice Silo** | 2×2 | -10 | Almacena +1500 Solaris adicionales |
| **Barracks** | 2×2 | -20 | Entrena infantería (`Light Infantry`, `Trooper`, `Engineer`, `Fremen`) |
| **Light Factory** | 2×2 | -25 | Produce vehículos ligeros (`Trike` / `Stealth Raider`, `Quad`) |
| **Heavy Factory** | 3×2 | -35 | Produce `Harvester`, tanques, `MCV` y unidades de Casa |
| **Outpost** | 2×2 | -50 | Activa el radar del minimapa (si no hay déficit de energía) |
| **Gun Turret** | 1×1 | -15 | Defensa rápida contra infantería y vehículos |
| **Rocket Turret** | 1×1 | -30 | Defensa de largo alcance (requiere `Outpost`) |
| **Repair Pad** | 3×2 | -30 | Repara vehículos aliados cercanos o estacionados |
| **High-Tech Factory** | 3×2 | -45 | Construye `Carryall` y habilita `Ornithopter Airstrike` (Atreides) |
| **Starport** | 3×3 | -50 | Compra directa CHOAM con entrega aérea por `Carryall` |
| **Ix Research Center** | 2×2 | -60 | Desbloquea `Sonic Tank`, `Devastator` o `Deviator` |
| **Palace** | 3×3 | -80 | Carga y activa la superarma / unidad especial de Casa |

## Unidades

`Light Infantry`, `Trooper`, `Engineer`, `Fremen` (Atreides), `Saboteur` (Ordos), `Harvester`, `Trike`, `Stealth Raider` (Ordos), `Quad`, `Combat Tank`, `Siege Tank`, `Missile Tank`, `Sonic Tank` (Atreides), `Devastator` (Harkonnen), `Deviator` (Ordos), `MCV`, `Carryall` y `Ornithopter`.

## Compilación y empaquetado

```bash
./scripts/build.sh test       # Ejecuta pruebas unitarias xUnit
./scripts/build.sh build      # Compila solución y proyecto Godot
./scripts/build.sh linux      # Exporta build/linux/Dune2000-Linux.x86_64
./scripts/build.sh windows    # Exporta build/windows/Dune2000-Windows.exe
./scripts/build.sh installers # Genera .deb y .zip
./scripts/build.sh all        # Pipeline completo
```
