# GDD — F1 — Gran Premio Táctico v1.0.0

## Visión general
Simulador táctico 2D cenital de Fórmula 1 que combina pilotaje directo accesible con toma de decisiones en tiempo real: gestión de 5 compuestos de neumáticos, recuperación/despliegue de energía ERS (`MGU-K`), ventanas de `DRS`, climatología cambiante y estrategia de paradas en boxes sobre los **24 circuitos reales** del calendario 2025–2026.

## Pilares de diseño
1. **Identidad real de circuitos**: trazados diferenciables mediante spline Catmull-Rom cerrado, longitudes reales, altitud atmosférica (p. ej. Ciudad de México a 2240 m) y curvas icónicas etiquetadas.
2. **Estrategia legible**: torre de 20 pilotos, neumáticos codificados por color, vueltas rápidas en púrpura y radio concisa del ingeniero en español.
3. **Accesibilidad desde el primer segundo**: zoom global `100%–200%`, paleta de alto contraste, popup `>= 200%` al pasar el ratón por la torre de tiempos y modo de movimiento reducido.

## Modos de juego
- **Gran Premio**: salida con 5 luces rojas, parrilla de 20 monoplazas (10 escuderías reales con selector de piloto) y banderas dinámicas.
- **Clasificación**: 3 vueltas con `DRS` libre en todas las zonas para buscar la vuelta rápida.
- **Campeonato**: estructura preparada para progresión por circuito y puntos.
