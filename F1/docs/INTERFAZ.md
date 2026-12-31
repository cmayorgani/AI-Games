# INTERFAZ — F1 — Gran Premio Táctico v1.0.0

## Distribución de pantalla
- **Barra superior (`HFlowContainer`)**: título/estado de carrera (circuito, vuelta, posición, bandera, clima, altitud), zoom `A- / Zoom% / A+`, `Vista: Arcade 3D / Arcade 2D / Mapa (V)`, `Trazada`, `Pausa`, `Instrucciones (?)` y `Ajustes`.
- **Panel izquierdo (`TimingTowerPanel`)**: torre vertical de 20 coches con posición, código de 3 letras, gap, badge de compuesto (`S/M/H/I/W`), paradas, insignia púrpura `FL` y borde punteado animado en la fila seleccionada. Hover despliega `DriverHoverPopup` al `>= 200%`.
- **Lienzo central (`TrackCanvas`)**:
  - **Arcade 3D (defecto):** vista trasera pseudo-3D con horizonte temático por circuito (nocturno/atardecer/costero/clásico), 110 segmentos proyectados con la curvatura real del spline, pianos rojo/blanco, pórticos de Meta y `ZONA DRS`, carteles de frenada, aviso superior de próxima curva, rivales en perspectiva y monoplaza del jugador grande con flap DRS verde, chispas y líneas de velocidad.
  - **Arcade 2D:** vista cenital cercana (`10.5 px/m`) con monoplazas grandes de 3 tonos, escapatorias, pianos, pit lane y zonas DRS verdes.
  - **Mapa del Circuito:** vista panorámica completa con los 20 coches.
- **Panel derecho (`TelemetryHudPanel`)**: velocidad `km/h`, marcha `1–8`, barra lineal de 12 LEDs RPM, `DRS`, barra delta, `ERS` + modo (`Build/Balanced/Overtake`), diagrama de 4 ruedas (`FL/FR/RL/RR` vida `%` y `°C`), botón `BOX (B)` + compuestos `1–5` y radio del ingeniero.

## Paletas incluidas
1. **Transmisión TV F1** (oscura, acento rojo `#E10600`).
2. **Muro de Boxes P31** (verde táctico estilo ATC).
3. **Alto Contraste (Baja Visión)** (negro puro, amarillo y cian).
