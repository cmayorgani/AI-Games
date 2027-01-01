# Carrier Ops — Simulador de Portaaviones v1.0.0

Simulador aeronaval táctico (**AI-Games Series #18**, **GNU GPL-3.0**) con **4 estaciones integradas** rediseñadas en alto contraste:

1. **Cubierta de Vuelo (`1`)**: vista cenital con pista angulada real, rampa *ski-jump* (`STOVL`/`STOBAR`), catapultas de vapor/EMALS con vapor animado, cables de arresto, elevadores de borde de cubierta, isla(s), siluetas reconocibles por modelo, personal de cubierta por colores (amarillo, rojo, azul, verde, café y blanco), fuego/humo a sotavento, rosa de viento, mar animado y estela con cabeceo/balanceo.
2. **Radar CATCC (`2`)**: pantalla PPI circular con barrido giratorio, anillos 3/6/9/12 MN, graduaciones de rumbo, trazas históricas, cono de aproximación final, *Marshal Stack*, alertas de *Bingo/Mayday* y estado **CASE I / II / III**.
3. **LSO — La Bola (`3`)**: espejo óptico **IFLOLS** (lente Fresnel verde/ámbar/rojo), barra *datum* horizontal, línea central, luces *wave-off*, aeronave en aproximación con estela de punta de ala, rumbo, velocidad, **AOA**, cable estimado, clima/visibilidad y registro de notas LSO.
4. **CIC Grupo de Combate (`4`)**: mapa táctico NTDS con anillos **SAM / CIWS**, cobertura **AWACS**, órbita **MQ-25**, amenazas enemigas (misiles antibuque, cazas hostiles y submarinos con sonar), estado de guerra electrónica (**EA-18G**) y cronograma 24h de ventanas de lanzamiento/recuperación.

## Flota y aeronaves

- **5 portaaviones reales:** `Nimitz (CVN-68)`, `Gerald R. Ford (CVN-78)` (EMALS), `Queen Elizabeth (R08)` (STOVL), `Charles de Gaulle (R91)` (CATOBAR nuclear francés) y `Liaoning (CV-16)` (STOBAR).
- **13 aeronaves navales:** `F/A-18E`, `F/A-18F`, `F-35C`, `F-35B`, `EA-18G Growler` (EW), `E-2D Hawkeye` (AWACS), `C-2A Greyhound` (COD), `MQ-25 Stingray` (Cisterna), `MH-60R Seahawk` (ASW/SAR), `MH-60S Knighthawk` (SAR/Vertrep), `Rafale M`, `Su-33 / J-15` y `MiG-29K`.

## Modos de juego y realismo

- **Modos:** Academia Naval (3 ejercicios), Operaciones/Misiones (8), Sandbox libre y **Campaña de 8 misiones encadenadas** (CAP, ataque sigiloso, SAR, reabastecimiento, guerra antisuperficie, noche STOBAR, tormenta/fuego y ofensiva final) con **ciclo de vuelo 24h** (*Flight Schedule* y *Charlie time*) y **guardado/carga JSON** (`user://carrier_ops_campaign.json`).
- **Dificultades:** `Cadete`, `Aviador` y `Almirante`.
- **Realismo:** clima configurable (visibilidad, techo, estado del mar, día/noche), viento sobre cubierta (`WOD`), cabeceo y balanceo que afectan al aterrizaje, procedimientos `CASE I / II / III`, *Bingo Fuel*, emergencias (falla hidráulica, fuego de motor, bajo combustible, aeronave dañada, *ramp strike*), puntuación LSO (`OK 3-Wire`, `OK`, `Fair`, `NoGrade`, `Cut`, `Bolter`, `WaveOff`, `RampStrike`), defensa `SAM / CIWS`, guerra antisubmarina (`ASW`) y guerra electrónica (`EA-18G`).

## Accesibilidad

- **Zoom global 100%–200%** con `ContentScaleFactor` (`Ctrl++` / `Ctrl+-` / `Ctrl+0` o botones `A-` / `Zoom` / `A+`).
- **3 paletas de color:** *Pri-Fly Nocturno*, *Radar Naval P31* y **Alto Contraste (Baja Visión)**.
- Opción **Reducir animaciones** y **Silenciar audio**.
- **Tarjetas y paneles adaptables** con ajuste de línea y desplazamiento vertical.
- **Banner de "Siguiente acción recomendada"** (prioridad táctica con salto a la vista y ejecución en 1 clic), **botones tácticos resaltados**, **selección de aeronaves por clic** en cubierta, radar CATCC o tarjetas de estado e **insignias en español** (`En Hangar`, `En Cubierta`, `En Catapulta`, `En Vuelo`, `Aproximación`, `BINGO`, `Emergencia`).

## Consola de comandos Pri-Fly (`/` o `Enter`)

Admite órdenes compuestas (ej. `ALVIENTO SUBIR CAT LANZAR`):

- `R <0..360>` (`HDG`, `RUMBO`), `V <nudos>` (`SPD`, `VEL`), `ALVIENTO` (`WIND`)
- `SUBIR [id]` (`ELEV`), `CAT [id] [cat]`, `LANZAR [cat]` (`LAUNCH`)
- `RECUPERAR [id]` (`RECOVER`), `WAVEOFF` (`ABORTAR`), `CISTERNA` (`REFUEL`)
- `DEFENSA` (`SAM`, `CIWS`), `ASW` (`TORPEDO`, `SUB`), `BOMBEROS` (`FIRE`)
- `CASO <I|II|III|1|2|3>` (`CASE`), `CLIMA <visMN> <techoFt> <mar0-9>` (`WEATHER`), `HORA <0..24>` (`TIME`)
- `DIFICULTAD <CADETE|AVIADOR|ALMIRANTE>` (`DIFF`), `EMERGENCIA [id] <HIDR|FUEGO|FUEL|DANO>` (`MAYDAY`)
- `VELSIM <1..8>` (`SPEED`), `PAUSA` (`PAUSE`), `CONTINUAR` (`RESUME`), `HORARIO`, `LSO`, `ESTADO`, `AYUDA`

## Compilación y pruebas

```bash
./scripts/build.sh test
./scripts/build.sh all
```

## Licencia

Distribuido bajo licencia **GNU General Public License v3.0 (`GPL-3.0`)**. Ver [LICENSE](LICENSE).
