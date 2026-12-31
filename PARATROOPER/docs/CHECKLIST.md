# Checklist de Verificación — Paratrooper v1.0.0

Licencia: **GNU GPL-3.0**

- [x] Estructura alineada con `ATC` / `BRICKBREAKER` / `BUBBLE-SHOT` (Godot 4.5 .NET + C# .NET 8 + xUnit).
- [x] `project.godot` con `boot_splash` centrado y `config/name="Paratrooper — Defensa Antiaérea"`.
- [x] `Paratrooper.sln` con los 3 proyectos agregados vía `dotnet sln add`.
- [x] `export_presets.cfg` Linux (`Paratrooper-Linux.x86_64`) y Windows (`Paratrooper-Windows.exe`) con copyright `GPL-3.0`.
- [x] Simulación pura 120 Hz: modos `Clasico1982` y `TacticoModerno`, corte de paracaídas, aplastamiento en tierra, pirámide de 4 en ambos lados, cazas y bombas, power-ups, oleadas y determinismo por semilla.
- [x] Suite xUnit con ≥ 20 pruebas deterministas.
- [x] UI Godot accesible: 3 paletas, zoom `100%–200%`, `ReducedMotion`, `UseMouseAim`, `F1` ayuda, `user://paratrooper_settings.cfg`.
- [x] Scripts y empaquetadores Linux `.deb` y Windows `.zip`/`.iss` (`AppId={{D4A27014-8C3E-4B1F-9E2A-100000000014}}`).
- [ ] Exportación release Godot Linux/Windows (pendiente de ejecutar secuencialmente después).
