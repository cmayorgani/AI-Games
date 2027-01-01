# Skyline CEO — Gestión Global de Aerolíneas v1.0.0

Simulador estratégico y económico de gestión mundial de aerolíneas (**AI-Games Series #17**, GNU **GPL-3.0**) con gráficos vectoriales 100% procedurales y accesibilidad para baja visión:

- **Mapa mundial procedural (Proyección Miller)**: costas simplificadas de los 6 continentes e islas principales, océano con degradado, cuadrícula lat/lon etiquetada, terminador día/noche solar opcional, zoom/paneo centrado (`−`/`+`/`Reset`, rueda y arrastre) y etiquetas anti-solape escaladas con zoom.
- **Rutas geodésicas (gran círculo)**: arcos slerp con manejo del antimeridiano ±180°, grosor y color por ocupación/rentabilidad (verde rentable, ámbar límite, rojo pérdidas), flechas de dirección, resaltado de ruta seleccionada, rutas de los 4 rivales IA en color tenue y aeronaves animadas con estela y silueta rotada.
- **50 aeropuertos internacionales reales** en 6 regiones (incluyendo los 13 de **ATC**): marcadores por tamaño y anillo dorado para hubs propios, tooltip detallado al pasar el ratón y tarjeta de detalle con demanda, pistas, slots y acciones rápidas.
- **14 modelos reales de aeronaves** en 4 categorías (`Regional`, `Pasillo Único`, `Doble Pasillo`, `Carguero`) con **siluetas vectoriales** propias en la flota y el mercado, filtros por categoría y barras de alcance, capacidad, eficiencia y condición/mantenimiento.
- **Panel de gestión con gráficas propias**: asesor guiado (*Siguiente paso recomendado* con salto rápido a pestaña), KPIs con iconos vectoriales, insignias de estado en rutas/flota, vista previa geodésica con semáforo de rentabilidad antes de abrir rutas, línea de evolución de caja, ingresos vs gastos diarios, barras horizontales de rentabilidad por ruta, donut de desglose de gastos y medidor semicircular de combustible Jet-A1/cobertura.
- **Accesibilidad y paletas**: 3 paletas (`Ejecutivo Nocturno`, `Carta Diurna` clara y `Alto Contraste`), zoom global de interfaz **100%–200%** (`ContentScaleFactor`, `Ctrl + +/-/0` o botones `A-`/`Zoom`/`A+`), fuentes legibles, ayuda `F1` integrada y guardado/carga JSON compatible hacia atrás.
- **Menú principal y resumen pulidos**: logo vectorial procedural, tarjetas de los 6 escenarios con nivel de dificultad, modos `Startup Global`, `Escenarios` y `Sandbox`, y pantalla de resumen con emblema, KPIs y gráfica histórica.

```bash
./scripts/build.sh test
./scripts/build.sh all
```
