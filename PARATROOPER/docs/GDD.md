# GDD — Paratrooper — Defensa Antiaérea v1.0.0

Licencia: **GNU GPL-3.0** · Autor: Carlos Mayorga Hernández (`@cmayorgani`)

## 1. Visión general
Defender una torreta antiaérea fija situada en `(480, 540)` dentro de una arena lógica de `960 × 600` (`GroundY = 556`) frente a helicópteros de desembarco, paracaidistas y cazas bombarderos.

## 2. Reglas clave
- **Cañón:** rotación restringida a `[-80°, +80°]`. Velocidad de giro por teclado: `155°/s`.
- **Puntuaciones base:**
  - Helicóptero: `+10 pts`
  - Paracaidista (cuerpo o caída fatal `≥ 65 u`): `+5 pts`
  - Aplastamiento de soldado en tierra: `+5 pts` extra por unidad
  - Caza bombardero: `+30 pts`
  - Bomba interceptada: `+15 pts`
- **Corte de paracaídas:** impactar la cúpula libera al soldado, que acelera a `420 u/s²`.
- **Pirámide de 4:** al reunirse `4` paracaidistas vivos en `LeftLanded` o `RightLanded`, escalan hacia la torreta durante `1.6 s`. Si completan el ascenso, impactan la base.
- **Modos:**
  - `Clasico1982`: 1 vida, `-1 pt` por disparo (piso en `0`), sin power-ups.
  - `TacticoModerno`: 3 vidas, multiplicador de combo hasta `x5`, power-ups `Flak`, `DobleCanon` y `Escudo`.
- **Ciclos de oleada:** objetivo `10 + (oleada - 1) × 4`, ciclando `Día` → `Atardecer` → `NocheRadar`.
