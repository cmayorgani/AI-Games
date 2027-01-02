# ASTEROIDES — Gravedad Cero

**Versión:** 1.0.0  
**Serie:** AI-Games Series  
**Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
**Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)  
**Licencia:** MIT

Arcade espacial vectorial con **física newtoniana de gravedad cero real (0G)** en un espacio toroidal `1920×1080`, fragmentación con **conservación del momento lineal**, asteroides metálicos, helados y volátiles con reacciones en cadena, potenciadores y audio procedural.

## Características v1.0.0

- **Gravedad Cero Real (0G):** al soltar los propulsores, la velocidad se conserva indefinidamente; frena con empuje contrario o con `Shift` (freno inercial). Incluye modo opcional *Asistencia de inercia* para práctica/juego casual.
- **Vuelo en 4 direcciones y diagonales:** `↑↓←→` / `WASD` con llamas visibles en las boquillas opuestas y vector de deriva punteado; puntería opcional desacoplada con ratón.
- **4 tipos de asteroides:**
  - `Rocoso`: fragmentación `Colosal → Grande → Mediano → Pequeño → destruido`.
  - `Metálico`: múltiples puntos de vida y grietas progresivas según daño.
  - `Helado`: mayor velocidad y estela azul cristalina.
  - `Volátil`: núcleo pulsante; desata ondas expansivas con reacción en cadena.
- **Potenciadores:** `Doble Disparo (2X)`, `Láser Perforante (PF)`, `Escudo Extra (ES)` y `Pulso de Choque (PC)`.
- **3 modos de juego:** `Oleadas` (pausa de 2 s entre rondas), `Infinito` y `Práctica`.
- **Accesibilidad y paletas:** zoom global `100%–200%` (`A- / Zoom % / A+`, `Ctrl++ / Ctrl+- / Ctrl+0`), `Movimiento reducido`, audio silenciable y 3 paletas (`Espacio Neón Cian`, `Radar Fósforo P31`, `Alto Contraste (Baja Visión)`).

## Documentación

- [Diseño del juego (GDD)](docs/GDD.md)
- [Especificación de interfaz](docs/INTERFAZ.md)
- [Arquitectura técnica](docs/ARQUITECTURA.md)
- [Checklist de verificación](docs/CHECKLIST.md)
- [Créditos y herramientas](CREDITS.md)
- [Guía de builds e instaladores](build/README.md)

## Compilación y pruebas

```bash
# Ejecutar pruebas xUnit y compilar C# + proyecto Godot en Release
./scripts/build.sh sim-only

# Exportar ejecutables nativos (requiere Godot 4.5 .NET / mono y plantillas 4.5.stable.mono)
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh linux
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh windows
GODOT_BIN=/ruta/a/godot-mono ./scripts/build.sh all
```

## Tecnología y autoría

- **Godot 4.5 .NET** · **C# .NET 8** · **xUnit** · **Google Antigravity / Google Gemini**
- Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
