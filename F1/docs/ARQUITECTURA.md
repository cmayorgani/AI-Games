# ARQUITECTURA — F1 — Gran Premio Táctico v1.0.0

## Separación de capas
1. **`src/F1.Simulation` (.NET 8 puro, sin dependencias de Godot)**:
   - `Vec2`: aritmética vectorial 2D inmutable.
   - `TrackSpline`: spline Catmull-Rom cerrado remuestreado por longitud de arco y proyección de puntos.
   - `CircuitCatalog` & `CircuitValidator`: 24 circuitos reales con validación geométrica y de metadatos.
   - `F1Models`: enumeraciones, catálogo de 5 neumáticos, 10 equipos/20 pilotos ficticios y DTOs.
   - `CarPhysics`: modelo Pacejka-lite con downforce $v^2$, densidad de aire por altitud, `MGU-K`, `DRS`, rebufo y pit limiter.
   - `F1Session`: bucle determinista con semilla, 20 coches, IA, 5 luces, banderas, clima y radio.
2. **`tests/F1.Simulation.Tests` (xUnit)**: pruebas unitarias de circuitos, spline, física y reglas de carrera.
3. **`src/F1.Godot` + `Main.cs` (Godot 4.5 .NET)**: presentación, tema, audio procedural, preferencias en `user://f1_settings.cfg` y modales accesibles.
