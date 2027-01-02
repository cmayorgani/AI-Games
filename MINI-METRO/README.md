# Mini Metro+ — Red de Metro

**AI-Games Series #23 · v1.0.0 · GNU GPL-3.0**

Simulador minimalista de diseño y gestión de redes de metro inspirado en la cartografía esquemática de Harry Beck. Conecta estaciones geométricas a lo largo de **20 ciudades del mundo**, optimiza transbordos multi-línea, cruza ríos con túneles/puentes y gestiona el crecimiento semanal antes de que una estación se sature.

## Características principales

- **20 ciudades curadas:** Londres, Nueva York, París, Tokio (Shinkansen), Berlín, Ciudad de México, Madrid, El Cairo, Sídney, Managua, Osaka (Shinkansen), Estocolmo, San Petersburgo, Montreal, San Francisco, Estambul, Hong Kong, São Paulo, Buenos Aires y Seúl.
- **4 modos de juego:**
  - `Normal`: gestión clásica con mejoras semanales y sobrecarga de 45 s.
  - `Sin Fin (Endless)`: modo zen sin derrota por saturación.
  - `Extremo`: las líneas no se pueden borrar, redirigir ni deshacer una vez colocadas.
  - `Creativo`: sandbox con recursos amplios y herramientas para añadir estaciones o cambiar su forma.
- **Enrutamiento inteligente multi-salto (BFS):** los pasajeros transbordan automáticamente entre líneas para alcanzar estaciones raras por el camino más corto.
- **Líneas octilineales 45°/90°:** desplazamiento paralelo automático en corredores compartidos, vista previa con coste de túneles en verde/rojo y edición completa incluso en pausa.
- **Mejoras semanales (cada domingo):** 1 Locomotora base + elección entre Nueva Línea, Vagón, Túneles, Intercambiador o Tren Exprés (Shinkansen 1.65×).
- **Accesibilidad:** 2 modos visuales (**Modo Oscuro** por defecto y **Modo Claro** con cambio rápido en la barra superior), 8 colores de línea aptos para daltonismo con etiquetas `L1..L8`, zoom de UI `100 %–200 %`, movimiento reducido y silencio rápido.
- **Audio procedural pentatónico:** síntesis en tiempo real con escala pentatónica (C4–E5) para embarques, entregas, nuevas estaciones, alertas y mejoras.

## Controles

- **Arrastrar estación → estación:** crear, extender, cerrar en loop o insertar en la línea activa.
- **Arrastrar segmento → estación:** insertar una estación intermedia.
- **Clic derecho en estación/segmento:** desconectar (deshabilitado en modo Extremo).
- **Ctrl+Z:** deshacer último cambio de topología (hasta 20 pasos; deshabilitado en Extremo).
- **P / Espacio:** pausar o reanudar · **F1:** ayuda · **Rueda / arrastre central o derecho:** zoom y paneo · **Doble clic:** recentrar mapa.

## Compilación y pruebas

```bash
dotnet test MiniMetro.sln -c Release
./scripts/build.sh all
```
