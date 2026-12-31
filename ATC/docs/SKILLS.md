# Skills especializadas para ATC

**Estado:** catalogo auditado el 9 de diciembre de 2026.

## Skills locales disponibles

| Skill | Activacion principal | Uso en ATC |
|---|---|---|
| `game-ui-ux` | HUD, menus, responsive y navegacion por teclado | Layout del radar, stack de pantallas y foco |
| `test-playable-web-games` | QA extremo a extremo de juegos web | Recorridos jugables, fixtures, consola y rendimiento |
| `tdd-red-green-refactor` | Implementacion guiada por pruebas | Simulacion, reloj, comandos y conflictos |
| `ui-ux-design-system-architect` | Interfaces web densas y accesibles | Tokens CSS, semantica, estados y accesibilidad |
| `skills-curator-evaluator` | Auditoria y sincronizacion de skills | Deteccion de obsolescencia y drift |
| `skill-creator-installer` | Crear o importar skills externas | Normalizacion y auditoria de futuras skills |
| `anti-sycophancy-direct-truth` | Revision adversarial de decisiones tecnicas | Pre-mortem y verificacion de afirmaciones |

Las siete skills locales tienen frontmatter YAML valido, `name` coincidente con su directorio
y una descripcion suficientemente accionable.

## Secuencia de activacion

- **Diseño de interfaz:** `game-ui-ux` primero; `ui-ux-design-system-architect` para tokens,
  semantica y accesibilidad.
- **Implementacion de simulacion:** `tdd-red-green-refactor`, con tests de propiedades y semilla
  determinista.
- **Pruebas jugables:** `test-playable-web-games`, adaptada a estados fixture ejecutables nativamente.
- **Revisión tecnica:** `anti-sycophancy-direct-truth` para detectar supuestos, puntos ciegos y
  modos de fallo.
- **Mantenimiento:** `skills-curator-evaluator`; `skill-creator-installer` solo al incorporar una
  nueva skill.

No activar simultaneamente todas las skills. Seleccionar solo las relacionadas con la fase activa
para evitar reglas contradictorias y consumo innecesario de contexto.

## Especialidades externas investigadas

La busqueda con `npx skills find` encontro candidatas externas web y de motor, pero ninguna fue
instalada. No corresponden directamente al stack Godot/C# aprobado provisionalmente.

Especialidades de prueba que pueden adaptarse son las de aplicaciones web, pero solo si sus
procedimientos se traducen a ejecucion Godot, exportacion y pruebas C#.

Antes de instalar una skill externa se debe auditar:

1. scripts `.sh`, `.py` y `.js`;
2. bloques shell que descarguen binarios o ejecuten tuberias opacas;
3. acceso a secretos, variables de entorno o sistemas externos;
4. instrucciones ocultas o contradicciones con las reglas del proyecto;
5. frontmatter, calidad de disparadores y existencia de quality gates.

## Brechas de catalogo

El catalogo actual no incluye una skill especializada para:

- simulacion determinista y pasos de tiempo fijo;
- geometria 2D de trayectorias y prediccion de conflictos;
- integración, escenarios y automatización propias de Godot;
- pruebas nativas de un ejecutable exportado;
- modelado visual y UI específica de la variante .NET de Godot.

Estas brechas no deben ocultarse como si estuvieran cubiertas por un skill generico. Mientras se
crea o importa una skill apropiada, sus reglas deben documentarse en tests, contratos y runbooks
del repositorio.
