# ROBOTS-WARS — Arena Táctica

**Versión:** `1.0.0` · **Serie:** AI-Games Series · **Licencia:** [MIT](../LICENSE)  
**Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
**Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)

Juego táctico cenital de combate entre mechs migrado y estandarizado sobre **Godot 4.5 .NET** y **C# .NET 8**, con núcleo de simulación puro desacoplado (`RobotsWars.Simulation`), pruebas automatizadas con **xUnit** (`RobotsWars.Simulation.Tests`) y audio procedural en tiempo real.

## Características principales

- **Arena táctica `25×17`** con 4 salidas anchas de 5 celdas, muros perimetrales, **barreras interiores destructibles** (con niveles de grietas y apertura de ruta) y **suelo electrificado** en salas avanzadas.
- **Línea de visión real (`HasLineOfSight`)**: raycast DDA en cuadrícula; los enemigos no disparan a ciegas a través de muros o barreras intactas.
- **5 clases hostiles + Jefe de Sector**:
  - `Scout` (Explorador): veloz y frágil.
  - `Trooper` (Soldado): táctico equilibrado con BFS.
  - `Heavy` (Blindado): lento, resistente, ráfaga de 3 proyectiles.
  - `Sniper` (Francotirador): emite un **láser punteado de aviso de 1.2 s** antes de disparar.
  - `EmpDrone` (Dron EMP): al ser destruido aturde a los enemigos cercanos.
  - `SectorBoss` (Jefe de Sector): aparece cada 5 salas con torretas orbitales destructibles.
- **Dos modos de reglas**:
  - **Táctico**: 3 puntos de casco, escudo recargable de 1 impacto, calor de arma con sobrecalentamiento, impulso (`Shift`) con invulnerabilidad breve y salidas bloqueadas hasta despejar la sala.
  - **Clásico Arcade**: 1 impacto fatal y salidas abiertas desde el inicio.
- **Armamento y recogibles**: Plasma (`1`), Láser Perforante (`2`), Dispersión (`3`), Pulso EMP (`4`) y kits de reparación.
- **Accesibilidad y UI táctica**: 3 paletas (**Ciber Cian**, **Fósforo P31 (Verde)**, **Alto Contraste (Baja Visión)**), zoom global `100%–200%` (`A- / % / A+`, `Ctrl++ / Ctrl+- / Ctrl+0`), movimiento reducido, silencio de audio y apuntado opcional con ratón.

## Controles

| Acción | Tecla / Control |
| --- | --- |
| Movimiento (8 direcciones) | Flechas `↑ ↓ ← →` (combinables) |
| Disparo (8 direcciones) | `W` / `A` / `S` / `D` (combinables) |
| Apuntado opcional con ratón | Activable en menú principal y ajustes |
| Impulso (Dash) | `Shift` (modo Táctico) |
| Cambiar arma / activar EMP | `1` Plasma · `2` Láser · `3` Dispersión · `4` EMP |
| Pausa y ajustes | `P` o `Esc` |
| Reiniciar partida | `R` |
| Instrucciones (alternar) | `F1` o botón `Instrucciones (?)` |
| Zoom global | `Ctrl++` / `Ctrl+-` / `Ctrl+0` |

## Compilación y pruebas

```bash
# Ejecutar pruebas unitarias xUnit y compilar Release (.NET 8)
./scripts/build.sh sim-only

# O directamente con dotnet CLI:
dotnet test RobotsWars.sln
dotnet build RobotsWars.sln -c Release
dotnet build RobotsWars.csproj -c Release

# Exportar binarios nativos e instaladores (requiere Godot 4.5 .NET)
./scripts/build.sh linux
./scripts/build.sh windows
./scripts/build.sh installers
```

## Documentación

- [Documento de diseño (GDD)](docs/GDD.md)
- [Diseño de interfaz y accesibilidad](docs/INTERFAZ.md)
- [Arquitectura técnica](docs/ARQUITECTURA.md)
- [Checklist de verificación v1.0.0](docs/CHECKLIST.md)
- [Créditos y atribuciones](CREDITS.md)

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
