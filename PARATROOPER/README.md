# Paratrooper — Defensa Antiaérea (v1.0.0)

Juego #14 de la serie **AI-Games**. Recreación moderna y accesible del clásico arcade de 1982 sobre **Godot 4.5 .NET**, **C# .NET 8** y simulación determinista desacoplada a **120 Hz** verificada con **xUnit**.

## Características principales
- **2 modos de juego:**
  - **Clásico 1982:** 1 vida, coste de `-1 pt` por disparo (piso mínimo `0`), sin power-ups.
  - **Táctico Moderno:** 3 vidas, multiplicador de combo (`x1`–`x5`), sin penalización por disparo y cápsulas flotantes (`Flak`, `Doble Cañón`, `Escudo`).
- **Mecánicas clásicas fieles:**
  - Torreta fija en `(480, 540)` con cañón rotatorio limitado a `[-80°, +80°]`.
  - Corte de paracaídas: los soldados caen con gravedad (`420 u/s²`); caídas `≥ 65 u` son fatales (`+5 pts`) y pueden neutralizar a soldados ya aterrizados (`+5 pts` extra).
  - Regla de la **pirámide de 4**: al acumularse 4 paracaidistas en un mismo flanco (`IZQ` o `DER`), se activa la escalada animada hacia la torreta.
  - **Cazas bombarderos** desde oleada 2 lanzando bombas dirigidas hacia la torreta (`+30 pts` caza, `+15 pts` bomba).
- **Oleadas y ciclos de cielo:** `Día` → `Atardecer` → `Noche Radar`.
- **Accesibilidad:** 3 paletas (*CGA Clásico 1982*, *Radar Nocturno P31*, *Alto Contraste / Baja Visión*), zoom UI `100%–200%`, modo movimiento reducido, silenciado rápido, puntería opcional con ratón y ayuda contextual (`F1`).

## Controles
- **Teclado:** `←/→` o `A/D` girar cañón · `Espacio`/`W`/`↑`/`Enter` disparar.
- **Ratón (opcional):** mover para apuntar · clic izquierdo para disparar.
- **Sistema:** `F1` o `?` instrucciones · `P`/`Esc` pausa y ajustes · `Ctrl++`/`Ctrl+-`/`Ctrl+0` zoom · `M` silenciar.

## Compilación y empaquetado
```bash
chmod +x scripts/build.sh packaging/build-linux-deb.sh packaging/build-windows-package.sh
./scripts/build.sh test       # Ejecuta la suite xUnit
./scripts/build.sh build      # Compila solución y proyecto Godot en Release
./scripts/build.sh all        # Exporta Linux/Windows y genera .deb y .zip
```

## Licencia y autoría
- Autor: **Carlos Mayorga Hernández (@cmayorgani)** — https://github.com/cmayorgani/AI-Games
- Licencia: **GNU GPLv3 (`GPL-3.0`)** — `Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (GPL-3.0)`
- Consulta [CREDITS.md](CREDITS.md) y [LICENSE](LICENSE).
