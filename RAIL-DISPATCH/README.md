# Rail Dispatch — Despacho y Red Ferroviaria

Simulador táctico de control y despacho ferroviario en tiempo real desarrollado en **Godot 4.5 .NET / C# .NET 8 / xUnit** como **AI-Games Series #20**.

- **Autor:** Carlos Mayorga Hernández (`@cmayorgani`)
- **Licencia:** GNU GPL-3.0 (ver [`LICENSE`](LICENSE))
- **Versión:** `1.0.0`

## Características principales

- **Red ferroviaria por grafos:** estaciones con andenes y pasajeros en espera, agujas/desvíos interactivos, portales de entrada y salida, curvas suaves, puentes de celosía metálica sobre ríos y túneles de mampostería bajo montañas.
- **Señalización manual y automática (ABS):** semáforos de 3 aspectos (`Verde`, `Amarillo`, `Rojo`) conmutables con un clic y actualizables a **Bloqueo Automático (ABS)** por tramo.
- **3 tipos de trenes articulados:**
  - **Cercanías (Commuter):** frecuente, realiza paradas regionales.
  - **Carga Pesada (Freight):** largo, lento, alto ingreso por entrega.
  - **Alta Velocidad (Express):** veloz, omite paradas menores y otorga bonificación de puntualidad.
- **8 redes regionales de campaña + Modo Infinito:** desde *Valle Verde* (bucle de adelantamiento básico) hasta *Gran Metrópoli* (nodo multi-ramal con puentes, túneles y tráfico mixto intenso).
- **Mejoras de red en partida:** apertura de vías de adelantamiento/bypass, instalación de señales ABS, modernización de velocidad (+20%) y ampliación de capacidad de andenes.
- **Accesibilidad:** 2 temas visuales (**Modo Oscuro** por defecto y **Modo Claro** con cambio rápido en la barra superior), escala global de interfaz `100 %–200 %`, opción de movimiento reducido, silencio de audio, ayuda `F1` y asesor de despacho integrado.

## Controles

| Acción | Control |
| --- | --- |
| Cambiar aguja / desvío | Clic izquierdo en el nodo de bifurcación |
| Cambiar semáforo (Verde/Amarillo/Rojo) | Clic izquierdo en el mástil de señal |
| Freno de emergencia (todos los trenes) | `Espacio` o botón en la barra lateral |
| Desplazar cámara | `WASD`, Flechas o arrastre con botón central/derecho |
| Zoom del mapa | Rueda del ratón (`0.55×–2.6×`) |
| Restablecer vista | Doble clic izquierdo |
| Zoom texto / interfaz | `A- / Zoom % / A+` o `Ctrl++ / Ctrl+- / Ctrl+0` (`100 %–200 %`) |
| Velocidad de simulación | Botón `Vel` (`0.75× / 1.00× / 1.50×`) |
| Pausa / Ayuda | `P` / `Esc` / `F1` |

## Compilación y empaquetado

```bash
./scripts/build.sh test       # Ejecuta pruebas unitarias xUnit
./scripts/build.sh build      # Compila solución y proyecto Godot
./scripts/build.sh linux      # Exporta build/linux/RailDispatch-Linux.x86_64
./scripts/build.sh windows    # Exporta build/windows/RailDispatch-Windows.exe
./scripts/build.sh installers # Genera .deb y .zip
./scripts/build.sh all        # Pipeline completo
```
