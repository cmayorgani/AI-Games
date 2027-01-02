# Centipede — Jardín Táctico v1.0.0

**Serie:** AI-Games Series (`v1.0.0`)  
**Autor:** Carlos Mayorga Hernández ([@cmayorgani](https://github.com/cmayorgani))  
**Repositorio:** [github.com/cmayorgani/AI-Games](https://github.com/cmayorgani/AI-Games)  
**Licencia:** [MIT](../LICENSE)

Reinterpretación táctica fiel al arcade clásico *Centipede* (1981) sobre **Godot 4.5 .NET** y **C# .NET 8**, con simulación pura determinista, IA auténtica de división del ciempiés, hongos destructibles y envenenados, araña con puntuación por proximidad, pulga, escorpión, audio procedural y accesibilidad para baja visión.

## Características principales

- **Grilla táctica `28×30`** con zona del jugador restringida a las **6 filas inferiores** (`y = 24..29`).
- **Hongos destructibles (`4 HP`)** con muescas visuales progresivas (`+1 pt` al destruir) y regeneración entre vidas (`+5 pts` por cada hongo reparado o curado).
- **IA auténtica de división**: al destruir un segmento del cuerpo (`+10 pts`), su casilla se convierte en un hongo normal y el segmento posterior se promueve a una **nueva cabeza independiente**. Destruir una cabeza otorga `+100 pts`.
- **Hongos venenosos**: el **Escorpión** (`+1000 pts`) envenena hongos en las filas `4..18`. Si una cabeza toca un hongo envenenado, se lanza en picada vertical recta hacia el fondo.
- **Araña**: rebota diagonalmente en la zona del jugador, devora hongos y otorga **`300` (lejos) / `600` (media) / `900` (quemarropa)** según la distancia.
- **Pulga**: aparece cuando hay menos de `5` hongos en la zona baja, siembra hongos nuevos al caer, tiene `2 HP`, se acelera tras el primer impacto y otorga `+200 pts`.
- **Modos de disparo**: **Clásico Arcade** (1 proyectil activo) y **Moderno Rápido** (hasta 3 proyectiles simultáneos).
- **Control híbrido**: teclado (`↑↓←→` / `WASD` + `Space`) y modo opcional con **ratón / trackball** limitado a la zona baja.
- **Accesibilidad**: 3 paletas (**Neón Arcade 1981**, **Jardín Fósforo P31**, **Alto Contraste**), zoom global (`100%–200%`), movimiento reducido y silenciado rápido.
- **3 vidas iniciales**, vida extra cada `10,000` puntos y récord persistente en `user://centipede_settings.cfg`.

## Compilación y pruebas

```bash
dotnet test Centipede.sln
dotnet build Centipede.sln -c Release
dotnet build Centipede.csproj -c Release
./scripts/build.sh sim-only
```

## Documentación

- [GDD](docs/GDD.md)
- [Interfaz y accesibilidad](docs/INTERFAZ.md)
- [Arquitectura](docs/ARQUITECTURA.md)
- [Checklist de entrega](docs/CHECKLIST.md)
- [Créditos](CREDITS.md)
- [Builds e instaladores](build/README.md)

## Licencia

Este proyecto se distribuye bajo la licencia **GNU General Public License v3.0 (GPL-3.0)**. Consulta el archivo [`LICENSE`](LICENSE) y la licencia en la raíz del repositorio.
