# Checklist de Entrega — Centipede v1.0.0

- [x] Estructura estándar ATC (`Centipede.sln`, `Centipede.csproj`, `Centipede.Simulation`, `Centipede.Godot`, `Centipede.Simulation.Tests`).
- [x] `project.godot` configurado para Godot 4.5 .NET (`1920×1080`, `canvas_items`, `expand`, `gl_compatibility`).
- [x] `Main.tscn` con nodo raíz `Control` full-rect y script `res://Main.cs`.
- [x] `export_presets.cfg` con presets Linux (`Centipede-Linux.x86_64`) y Windows (`Centipede-Windows.exe`) con `embed_pck=true`.
- [x] Simulación pura determinista en grilla `28×30` con zona de jugador de `6` filas.
- [x] Hongos destructibles (`4 HP`), daño progresivo y regeneración entre vidas (`+5 pts`).
- [x] IA auténtica de división del ciempiés y picada vertical por hongos envenenados.
- [x] Araña (`300/600/900`), Pulga (`2 HP`, aceleración, `+200`), Escorpión (`+1000`).
- [x] Vidas extra cada `10,000` puntos, progresión de oleadas y récord persistente.
- [x] Audio procedural sin dependencias externas y 3 paletas accesibles.
- [x] Icono SVG, scripts de build y empaquetado Linux `.deb` / Windows `.zip` + Inno Setup con GUID único.
- [x] Verificación automática (`dotnet test`, `dotnet build -c Release`, `bash -n`) con 0 errores y 0 advertencias.
