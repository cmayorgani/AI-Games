# Skyline Flight — Simulador de Vuelo 3D (`FLIGHT-SIM`)

**AI-Games Series #22** — Simulador de vuelo 3D con física 6-DOF, 4 aeronaves, 6 regiones deterministas, escuela de vuelo (6 lecciones), 5 desafíos civiles y tácticos, piloto automático PID con ILS CAT II, PAPI en tiempo real, radio ATC y cabina de cristal (HUD + PFD + ND/Radar).

- **Autor:** Carlos Mayorga Hernández (`@cmayorgani`)
- **Licencia:** GNU GPL-3.0 (ver [LICENSE](LICENSE))
- **Motor:** Godot Engine 4.5 .NET (`gl_compatibility`), C# .NET 8, xUnit

## Aeronaves
1. **Cessna 172 Skyhawk** — Entrenador de ala alta, tren fijo, ideal para escuela y circuitos visuales.
2. **Twin Turboprop** — Biturbohélice regional, tren retráctil, reversa y gran ascenso.
3. **Jet Comercial A320** — Birreactor turbofán, spoilers, reversa, ILS/AP completo.
4. **Caza Táctico F-16** — Supersónico con postcombustión, alta agilidad G, HUD militar y radar aire-aire.

## Regiones (16 km × 16 km)
1. **Bahía Calma** — Costa tranquila de entrenamiento.
2. **Valle Alpino** — Anillo montañoso con valle central.
3. **Isla del Viento** — Pista corta oceánica con viento cruzado.
4. **Metrópoli Nocturna** — Rascacielos iluminados y aproximación ILS CAT II.
5. **Archipiélago Tropical** — 3 aeropuertos en islas distintas para vuelo punto a punto y ATC.
6. **Desierto / Cañón** — Meseta alta (~1100 m) con aire menos denso.

## Controles principales
| Tecla | Acción |
| --- | --- |
| `↑/↓` o `W/S` | Cabeceo (pitch) |
| `←/→` o `A/D` | Alabeo (roll) / dirección en tierra |
| `Q / E` | Timón de dirección (rudder) |
| `Shift / Ctrl` o `= / -` | Potencia (throttle) |
| `F` | Flaps |
| `G` | Tren de aterrizaje |
| `B` | Frenos de rueda |
| `X` | Spoilers / reversa en tierra |
| `Z` | Piloto automático (AP) |
| `C` | Cambiar cámara (Cabina / Exterior / Torre) |
| `M` | Alternar control por ratón (mouse yoke) |
| `Espacio` | Interceptar blanco (táctico) / freno rápido en tierra |
| `P` / `Esc` | Pausa / Menú |
| `F1` | Ayuda y tabla de controles |
| `Ctrl++ / Ctrl+- / Ctrl+0` | Zoom global de interfaz (`100%–200%`) |

## Compilación y pruebas
```bash
dotnet test FlightSim.sln -c Release
./scripts/build.sh all
```
