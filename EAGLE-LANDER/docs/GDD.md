# GDD — Eagle Lander (`v1.0.0`)

## 1. Visión general
**Eagle Lander — Descenso Lunar** es un simulador 2D determinista de aterrizaje propulsivo inspirado en el módulo lunar Apollo y las misiones modernas de recuperación vertical. Forma parte de **AI-Games Series** bajo licencia MIT.

## 2. Astros y progresión de dificultad

| Nivel | Astro | Sitio | Gravedad | Dificultad | Particularidades |
| --- | --- | --- | --- | --- | --- |
| 1 | Luna | Mar de la Tranquilidad | `1.62 m/s²` | Fácil | Sin atmósfera ni viento. Referencia Apollo. |
| 2 | Europa | Grietas Hielo | `1.31 m/s²` | Media | Pads más estrechos sobre crestas heladas. |
| 3 | Marte | Cráter Jezero | `3.72 m/s²` | Alta | Atmósfera tenue, arrastre y viento lateral. |
| 4 | Titán | Lagos de Metano | `1.35 m/s²` | Difícil | Niebla densa y ráfagas impredecibles. |
| 5 | Tierra | Plataforma Oceánica | `9.81 m/s²` | Experto | Gravedad terrestre, viento marino y barcaza oscilante. |

## 3. Modos de vuelo
- **Clásico Asistido:** conserva la jugabilidad accesible original (`↑` motor, `←`/`→` propulsores laterales, nave vertical).
- **Simulación Apollo:** empuje modulable `0%–100%` (`W`/`S` o `↑`/`↓`) y rotación RCS (`Q`/`E` o `←`/`→`), con límite de inclinación de `±6°` al contacto.

## 4. Reglas de aterrizaje y puntuación
El contacto se considera seguro cuando:
1. El centro del módulo cae dentro de los límites del pad (`PAD x1 / x2 / x3` o `BARCAZA x1 / x2 / x3`).
2. `|VSPD|` y `|HSPD|` no superan el límite del astro.
3. En modo Apollo, `|ANG| ≤ 6°`.

La puntuación combina base de contacto + precisión al centro + suavidad vertical y horizontal + combustible restante (si no es infinito) + alarmas `1201`/`1202` reconocidas (`PRO`), multiplicado por el factor del pad (`x1`, `x2` o `x3`).

## 5. Dinámica física
- Paso fijo `1/120 s` con integración Euler simpléctica.
- Masa variable (`DryMass = 8500 kg`, `FuelMass = 6700 kg`).
- Cálculo continuo de `Δv` restante mediante la ecuación de Tsiolkovsky.
- Pluma de polvo de regolito / rocío marino bajo `30 m` AGL con motor activo.
- Arco balístico predictivo que incluye gravedad, arrastre atmosférico y viento actual.
