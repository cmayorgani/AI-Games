# GDD — Pinball — Mesa Arcade v1.0.0

## Visión general
Pinball arcade 2D de precisión física, estética luminosa retro-moderna y accesibilidad de primera clase (3 paletas, zoom 100–200 %, movimiento reducido, teclado y ratón/toque).

## Mesas incluidas
1. **Neón Arcade 1985 (`neon-arcade`)**: gravedad 615 px/s², flippers de 74 px, física clásica equilibrada.
2. **Estación Espacial P31 (`space-p31`)**: gravedad 710 px/s², bumpers cerrados y mayor velocidad de expulsión.
3. **Mesa Clásica Alto Contraste (`classic-contrast`)**: gravedad 560 px/s², flippers de 80 px con brecha central más tolerante.

## Bucle de juego y puntuación
- **Partida**: 3 bolas por sesión. **Bola Extra** automática al alcanzar `50,000` pts.
- **Émbolo (Plunger)**: carga `0..100 %`; entre `72 %` y `88 %` habilita ventana de **Skill Shot** (`+2,500` pts al entrar en un carril superior).
- **Pop Bumpers (3)**: `100 × mult` por impacto con destello e impulso radial.
- **Slingshots (2)**: `150 × mult` con patada diagonal hacia arriba y adentro.
- **Drop Targets (4)**: `250 × mult` cada uno. Al abatir los 4: avanza multiplicador (`1→2→3→5→8`), reinicia banco, suma `2,000 × mult` y dispara **MULTIBOLA** (hasta 3 bolas) activando **JACKPOT (10,000 pts)**.
- **Carriles A-I-G (3)**: los flippers rotan luces (*lane change*); encender los 3 otorga `+5,000` pts y avanza el multiplicador.
- **Ball Save (8 s)**: ventana de gracia única por bola tras el lanzamiento inicial.
- **Nudge / Tilt**: empujón con ventana móvil de 4.5 s; 3 empujones rápidos disparan `TILT`, desactivando flippers y bobinas hasta que caiga la bola.
