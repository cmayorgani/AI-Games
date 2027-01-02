# Scorched Tanks — Artillería Balística (AI-Games Series #21)

Juego de artillería balística por turnos en **C# .NET 8** y **Godot Engine 4.5 .NET** con terreno **píxel-destructible (`960×540`)**, física de viento y gravedad por bioma, **8 biomas**, **12 armas y utilidades**, **IA balística** (3 dificultades), **Hotseat local 2–4 jugadores** y **Tienda táctica entre rondas**.

## Características principales

- **Terreno píxel-destructible 2.5D (`960×540`):** capas geológicas procedurales (superficie, estratos de tierra/roca, lecho rocoso indestructible y bordes carbonizados con brasas al abrir cráteres). Actualización incremental sobre `ImageTexture`.
- **Gravedad de tanques y Paracaídas:** cuando el suelo bajo un tanque se destruye, el tanque cae y sufre daño proporcional a la altura, mitigado automáticamente si posee un **Paracaídas**.
- **8 Biomas:**
  1. `Desierto` (dunas clásicas, `1.00×`)
  2. `Alpino` (picos escarpados, `1.02×`)
  3. `Lunar` (baja gravedad `0.42×`, cráteres afilados, viento mínimo)
  4. `Volcánico` (calderas dentadas, `1.08×`)
  5. `Cañón` (mesetas y caídas profundas, `1.00×`)
  6. `Tundra` (colinas heladas con ráfagas árticas, `0.96×`)
  7. `Costa` (terrazas sobre acantilados, `1.00×`)
  8. `Nocturno` (cresta de alto viento bajo estrellas, `0.98×`)
- **12 Armas y Utilidades:**
  1. `Obús Estándar` (ilimitado)
  2. `Mortero Pesado` (mayor cráter y explosión)
  3. `Racimo MIRV` (se divide en el ápice en 5 submuniciones)
  4. `Perforador de Búnker` (atraviesa roca antes de detonar)
  5. `Napalm` (fuego líquido que fluye pendiente abajo)
  6. `Rodadora` (rueda por pendientes antes de explotar cerca del enemigo)
  7. `Láser Táctico` (hitscan recto que ignora viento y gravedad)
  8. `Rifle Rail` (proyectil hiperveloz casi plano que atraviesa crestas finas)
  9. `Ojiva Táctica` (explosión y cráter nuclear masivo)
  10. `Escudo Deflector` (absorbe hasta +50 de daño)
  11. `Paracaídas` (despliegue automático contra daño de caída)
  12. `Teletransporte` (reubica el tanque a la columna elegida)
- **Modos y Economía:** `1P vs IA` (1–3 oponentes: `Iniciado` / `Artillero` / `Balístico`) y `2–4P Local (Hotseat)` a `3 / 5 / 10` rondas con **Tienda entre rondas** (créditos por daño, bajas y victorias + refuerzo de blindaje).
- **Accesibilidad:** zoom global de UI `100%–200%` (`ContentScaleFactor`, `A- / Zoom % / A+`, `Ctrl++ / Ctrl+- / Ctrl+0`), **3 paletas** incluyendo **Alto Contraste**, emblemas de forma por jugador (`● ◆ ▲ ■`), silencio de audio, movimiento reducido y ayuda `F1`.
- **Audio procedural:** `AudioStreamGenerator` (cañón, mortero, láser, rail, MIRV, derrumbe, explosión, onda nuclear, escudo, teletransporte, paracaídas, napalm y caja registradora).

## Controles

- **Ratón:** clic y arrastrar para apuntar ángulo y potencia (o clic en columna durante `Teletransporte`).
- **Teclado:** `←/→` ángulo · `↑/↓` potencia (`Shift` para pasos de `5`) · `Q/E` arma · `A/D` mover tanque · `Espacio/Enter` disparar · `P/Esc` pausa · `F1` ayuda · `Ctrl++ / Ctrl+- / Ctrl+0` zoom.

## Tests, Compilación y Empaquetado

```bash
# Tests unitarios xUnit (simulación pura .NET 8)
dotnet test ScorchedTanks.sln -c Release

# Build completo (tests + binarios Linux/Windows + .deb + .zip)
./scripts/build.sh all

# Smoke test headless en Godot 4.5 .NET
~/.local/bin/godot-mono --headless --quit-after 30 --path .
```

Salidas generadas en `build/`:
- `build/linux/ScorchedTanks-Linux.x86_64`
- `build/windows/ScorchedTanks-Windows.exe`
- `build/installers/scorched-tanks_1.0.0_amd64.deb`
- `build/installers/ScorchedTanks-Windows-1.0.0-x64.zip`
- Script Inno Setup: `packaging/windows/scorched-tanks-setup.iss`

## Licencia y Créditos

Distribuido bajo licencia **GNU GPL-3.0**. Ver `LICENSE` y `CREDITS.md`.
Autor: **Carlos Mayorga Hernández (`@cmayorgani`)** — [AI-Games](https://github.com/cmayorgani/AI-Games).
