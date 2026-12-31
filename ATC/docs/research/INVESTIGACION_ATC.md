# Investigacion: ATC (Air Traffic Control)

**Fecha de consulta:** 17 de noviembre de 2026  
**Proposito:** reunir una base fiable para diseñar un juego de control de trafico aereo (ATC).

> **Alcance y seguridad:** la parte normativa de este documento se basa principalmente en publicaciones de la FAA de Estados Unidos. Los procedimientos y minimos dependen del pais, el espacio aereo, el equipo y las reglas locales. Este resumen sirve para investigacion y diseño de un juego; no es material de entrenamiento ni una guia para operar aeronaves.

## 1. Que significa ATC

ATC significa *Air Traffic Control* (control de trafico aereo). Es el servicio que coordina movimientos de aeronaves para prevenir colisiones, mantener un flujo de trafico ordenado y agil, y proporcionar alertas e informacion de seguridad. La FAA establece como prioridad principal separar aeronaves y emitir alertas de seguridad; las demas tareas se atienden segun la situacion y la carga de trabajo.

ATC no es una sola torre ni una persona que controla cada avion desde el despegue hasta el aterrizaje. El servicio se divide entre instalaciones y sectores. Los controladores comparten informacion y transfieren la responsabilidad cuando una aeronave pasa de un area a otra.

## 2. Instalaciones y fases del vuelo

La organizacion exacta cambia entre paises, pero el flujo habitual alrededor de un aeropuerto grande puede representarse asi:

1. **Control de autorizaciones (clearance delivery):** comunica autorizaciones de salida y condiciones de vuelo cuando la instalacion ofrece este puesto.
2. **Control de tierra (ground):** coordina el movimiento de aeronaves y vehiculos por calles de rodaje y plataformas bajo su jurisdiccion.
3. **Control local o torre (tower/local):** gestiona operaciones de pista, como despegues y aterrizajes, y el trafico cercano que se le haya delegado.
4. **Control de salida y aproximacion (departure/approach):** organiza salidas y llegadas en el area terminal, dirige aeronaves hacia rutas o aproximaciones y mantiene separacion segun corresponda.
5. **Centro de control en ruta (ARTCC en la terminologia FAA):** presta servicio principalmente a vuelos IFR durante la fase en ruta, a traves de sectores que cubren distintas areas.

Una llegada puede pasar del centro a aproximacion y luego a torre. Una salida puede recorrer la secuencia inversa. La transferencia, conocida como *handoff*, permite que el siguiente controlador acepte la aeronave y se haga cargo de la comunicacion o del control segun los procedimientos aplicables.

La torre ordena el trafico del aeropuerto y sus inmediaciones. Los centros atienden principalmente aeronaves IFR en ruta. Las instalaciones de aproximacion conectan ambas escalas. Estas funciones pueden combinarse o tener nombres distintos segun el aeropuerto y el pais.

## 3. Espacio aereo, IFR y VFR

El espacio aereo se organiza en areas con reglas y servicios diferentes. En Estados Unidos, la FAA clasifica espacio controlado como clases A, B, C, D y E, ademas de espacio no controlado y otras areas especiales. Los requisitos de autorizacion, comunicacion, equipo y servicio varian segun la clase.

- **IFR (*Instrument Flight Rules*):** reglas de vuelo por instrumentos. En el marco descrito por la FAA, las operaciones IFR en espacio controlado requieren un plan IFR y una autorizacion ATC. Se proporciona separacion IFR estandar conforme a las reglas aplicables.
- **VFR (*Visual Flight Rules*):** reglas de vuelo visual. Las obligaciones de comunicacion, autorizacion y servicio dependen del espacio aereo. La informacion de trafico puede ofrecerse segun la carga de trabajo; no equivale por si sola a separacion.
- **Separacion:** una responsabilidad de control para mantener aeronaves apartadas conforme a minimos autorizados. No debe confundirse con un aviso de trafico.
- **Aviso de trafico:** informacion sobre otras aeronaves que ayuda a mantener conciencia situacional. Su disponibilidad puede depender de la carga de trabajo y la cobertura.

La clase A estadounidense, por ejemplo, generalmente se extiende desde 18,000 pies MSL hasta FL600 y opera bajo IFR salvo autorizacion. Esa descripcion es propia del sistema de EE. UU.; no debe asumirse como una regla mundial.

## 4. Como representa ATC el trafico

En un entorno de vigilancia, los controladores usan una pantalla con objetivos que representan aeronaves y bloques de datos asociados. La vigilancia puede combinar radar, transpondedores, ADS-B y automatizacion, segun el sistema. Un bloque puede mostrar identificacion, altitud y otros datos operacionales.

Conceptos importantes:

- **Identificacion radar:** asociar con confianza un objetivo de la pantalla a una aeronave concreta. La FAA describe metodos como correlacionar una posicion reportada con el objetivo o pedir que el piloto use la funcion IDENT del transpondedor/ADS-B.
- **Vector:** rumbo asignado por el controlador para guiar una aeronave. No es lo mismo que una ruta completa.
- **Altitud asignada:** instruccion vertical que forma parte del control y de la separacion.
- **Handoff:** transferencia de una aeronave entre sectores o instalaciones.
- **Data block:** etiqueta de datos vinculada al objetivo; conservar la asociacion correcta es esencial para no confundir aeronaves.
- **Pista de progreso / registro de vuelo:** soporte de datos usado para seguir autorizaciones, ruta y estado. El formato real varia; no todas las instalaciones usan una tira de papel.

Una pantalla de radar no es una imagen perfecta ni universal. La identificacion puede perderse, la cobertura puede variar y las etiquetas pueden requerir gestion. En el juego se puede simplificar, pero conviene representar visualmente la posicion, el rumbo, la altitud y la tendencia de movimiento.

## 5. Comunicacion controlador-piloto

La radio es una parte central del trabajo. Los mensajes deben ser breves, claros y dirigidos a la aeronave correcta. El formato FAA para una primera llamada incluye identificacion de la aeronave, identificacion de la unidad ATC y el mensaje; las llamadas posteriores pueden abreviarse cuando esta permitido.

Las autorizaciones e instrucciones requieren acuse de recibo. El controlador verifica que las partes importantes del *readback* sean correctas. La FAA destaca, entre otros ejemplos, el readback de instrucciones de mantenerse fuera de una pista (*hold short*) y la pista asignada al recibir instrucciones de rodaje, salida o aterrizaje.

Un ciclo util para representar en un juego es:

1. El controlador emite una instruccion.
2. El piloto la acusa o la repite.
3. El controlador confirma, corrige o emite otra instruccion.
4. La aeronave cambia su trayectoria o estado conforme a la instruccion.

Esto crea una diferencia importante entre **emitir** una orden y **saber que fue recibida y entendida**. En un juego, esa diferencia puede convertirse en una mecanica de confirmacion, mensajes incompletos o errores de readback.

La fraseologia y los ejemplos publicados por la FAA son especificos de su sistema. Para un juego en español se puede usar fraseologia ficticia simplificada, siempre que sea consistente y no se presente como fraseologia real certificada.

## 6. Separacion y conflictos

La separacion puede ser vertical, lateral o longitudinal, y puede establecerse por vigilancia radar u otros procedimientos autorizados. Los minimos no son una distancia universal aplicable a todo trafico:

- La FAA publica minimos radar terminal de 3 NM en ciertos modos y condiciones, y 5 NM en otros modos o contextos.
- Para aeronaves IFR, la separacion vertical publicada incluye 1,000 pies hasta FL410 en condiciones aplicables, con excepciones y requisitos adicionales.
- La estela turbulenta puede exigir separacion adicional entre ciertas categorias de aeronaves.
- Las condiciones, el equipo, el nivel de vuelo, las cartas locales y los acuerdos entre instalaciones afectan los procedimientos que se pueden usar.

Por tanto, el juego no deberia mostrar un unico circulo de "distancia segura" como regla real. Para una mecanica arcade se puede definir un umbral propio, claramente ficticio, y modelar conflictos con la distancia prevista entre trayectorias.

Una simplificacion jugable de deteccion de conflicto puede comparar:

- distancia horizontal entre dos aeronaves;
- diferencia de altitud;
- velocidad y rumbo actuales;
- distancia minima prevista en los proximos segundos;
- tiempo disponible para que una instruccion tenga efecto.

Un cruce de trayectorias no siempre es un conflicto si las aeronaves estan suficientemente separadas verticalmente o en tiempo. Del mismo modo, dos objetivos que parecen separados en la pantalla pueden converger. La prediccion importa mas que la posicion instantanea.

## 7. Llegadas, aproximaciones y pista

Las llegadas se secuencian para que puedan incorporarse a una aproximacion y aterrizar de forma ordenada. El controlador puede asignar una ruta o procedimiento de llegada, una altitud y, cuando corresponda, vectores hacia la aproximacion final. La FAA documenta autorizaciones de llegada que incluyen destino, ruta, altitud, esperas e instrucciones de comunicacion.

En un aeropuerto, la pista en uso, el viento, la ocupacion de pista y la secuencia de llegadas y salidas afectan el flujo. Una aeronave que aterriza necesita espacio antes de que otra pueda usar la pista, y la separacion puede aumentar por estela turbulenta u otras condiciones. El control de tierra y el control local coordinan trafico en superficies y pista segun sus responsabilidades.

Una **aproximacion frustrada** (*missed approach*) o un **go-around** ocurre cuando el aterrizaje no se completa. En lugar de tratarlo como un simple error fatal, un juego puede convertirlo en un evento que exige volver a secuenciar la aeronave y revisar conflictos.

## 8. Prioridades, carga de trabajo y emergencias

La tarea mas critica es mantener la seguridad. La FAA indica que separar aeronaves y emitir alertas de seguridad tienen prioridad. El volumen de trafico, la congestion de frecuencia, la calidad de vigilancia y la carga de trabajo pueden limitar los servicios adicionales.

Las emergencias requieren flexibilidad y priorizacion. En el procedimiento FAA, *Mayday* identifica una condicion de peligro grave y *Pan-Pan* una situacion urgente; si el controlador considera que existe una emergencia aunque no se hayan pronunciado esas palabras, debe tratarla como tal. El controlador obtiene la informacion necesaria, presta la maxima asistencia posible y coordina otros recursos.

La toma de decisiones no es solo "evitar choques". El controlador debe elegir que atender primero, preservar la claridad de la comunicacion y mantener una imagen fiable del trafico. En un juego, esto se refleja mejor con prioridades y consecuencias graduales que con una puntuacion basada unicamente en la cantidad de aviones atendidos.

## 9. Glosario breve

| Termino | Significado |
|---|---|
| ATC | Air Traffic Control; control de trafico aereo. |
| ATIS | Servicio automatizado que transmite informacion aeroportuaria y meteorologica pertinente. |
| ARTCC | Centro de control en ruta de la FAA estadounidense. |
| ADS-B | Sistema de vigilancia dependiente que transmite informacion de posicion de aeronaves. |
| IFR / VFR | Reglas de vuelo por instrumentos / reglas de vuelo visual. |
| MSL | Altitud sobre el nivel medio del mar. |
| FL | Nivel de vuelo, una referencia de altitud de presion usada a partir de ciertos niveles. |
| NM | Milla nautica. |
| Readback | Repeticion o acuse de recibo de una autorizacion o instruccion por parte del piloto. |
| Handoff | Transferencia coordinada de una aeronave a otro sector o instalacion. |
| Vector | Rumbo asignado para guiar una aeronave. |
| Go-around | Maniobra para interrumpir una aproximacion y volver a volar, en vez de aterrizar. |
| Separacion | Minimo autorizado entre aeronaves para mantenerlas apartadas. |

## 10. Aplicacion al diseño del juego

### Bucle principal recomendado

1. Aparecen aeronaves con identificacion, destino, rumbo, altitud y velocidad.
2. El jugador selecciona una aeronave y le asigna instrucciones.
3. Los pilotos responden y las trayectorias se actualizan con un pequeño retraso.
4. El sistema predice conflictos y da avisos con tiempo para actuar.
5. Las aeronaves llegan, aterrizan, salen del sector o requieren atencion especial.
6. La puntuacion equilibra seguridad, flujo, demoras y carga de trabajo.

### Interfaz de radar

- Simbolos de aeronaves con vector de rumbo.
- Etiquetas legibles con distintivo, altitud y velocidad.
- Diferenciacion clara entre aeronaves seleccionadas, conflictos y emergencias.
- Un panel de mensajes que muestra instruccion, readback y confirmacion.
- Indicadores de pista, viento y capacidad del aeropuerto.
- Herramientas de pausa o velocidad reducida para aprendizaje y depuracion.

### Controles iniciales

- Cambiar rumbo.
- Asignar altitud.
- Reducir o aumentar velocidad.
- Aprobar una secuencia o aproximacion.
- Iniciar una espera o redirigir una aeronave.
- Reconocer una alerta y atender una emergencia.

Conviene comenzar con un sector pequeño y pocas aeronaves. Primero se puede modelar el conflicto horizontal y vertical con reglas propias del juego; despues agregar pista, secuencias, clima, fallos y readbacks. No hace falta simular cada regla operacional real para que la experiencia transmita las decisiones esenciales.

### Progresion y puntuacion

- Aumentar gradualmente la densidad de trafico.
- Introducir aeronaves mas rapidas o lentas, diferentes destinos y cruces.
- Agregar viento, cierres temporales de pista, aproximaciones frustradas y emergencias.
- Puntuar la seguridad por encima del rendimiento; evitar incentivos que recompensen asumir riesgos.
- Penalizar instrucciones contradictorias, perdida de seguimiento, conflicto no resuelto y demora evitable.
- Dar feedback comprensible: que aeronaves convergieron, cuanto tiempo quedaba y que alternativas habia.

### Diferencia entre simulacion y realidad

El juego debe indicar claramente que sus distancias, tiempos, fraseologia y reglas son simplificaciones. Un modelo divertido puede inspirarse en operaciones reales sin reproducir minimos legales ni prometer entrenamiento. Las reglas de un juego deben ser consistentes, visibles y comprobables; las operaciones reales requieren las publicaciones vigentes y la autoridad competente.

## 11. Fuentes consultadas

Publicaciones oficiales de la Federal Aviation Administration (FAA), consultadas el 17 de noviembre de 2026:

1. [FAA Order JO 7110.65BB - Air Traffic Control](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/) — procedimientos y fraseologia ATC. La pagina indica vigencia desde el 9 de julio de 2026, Change 3.
2. [JO 7110.65, Chapter 2, General Control](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap2_section_1.html) — proposito del servicio, prioridades y factores de carga de trabajo.
3. [JO 7110.65, Chapter 2, Radio and Interphone Communications](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap2_section_4.html) — comunicaciones, acuses y readbacks.
4. [JO 7110.65, Chapter 4, IFR Arrival Procedures](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap4_section_7.html) — autorizaciones y procedimientos de llegada.
5. [JO 7110.65, Chapter 4, Altitude Assignment and Verification](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap4_section_5.html) — separacion vertical y asignacion de altitud.
6. [JO 7110.65, Chapter 5, Radar Identification](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap5_section_3.html) — identificacion radar y estado de contacto.
7. [JO 7110.65, Chapter 5, Radar Separation](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap5_section_5.html) — aplicacion y minimos de separacion radar.
8. [JO 7110.65, Chapter 10, Emergencies](https://www.faa.gov/air_traffic/publications/atpubs/atc_html/chap10_section_1.html) — determinacion y asistencia en emergencias.
9. [Aeronautical Information Manual (AIM)](https://www.faa.gov/air_traffic/publications/atpubs/aim_html/) — guia oficial de informacion de vuelo y procedimientos ATC. La pagina indica vigencia desde el 9 de julio de 2026, Change 3.
10. [AIM, Chapter 3, Controlled Airspace](https://www.faa.gov/air_traffic/publications/atpubs/aim_html/chap3_section_2.html) — clases de espacio aereo y servicios.
11. [AIM, Chapter 4, Services Available to Pilots](https://www.faa.gov/air_traffic/publications/atpubs/aim_html/chap4_section_1.html) — funciones de centros, torres y servicios relacionados.
12. [FAA Pilot/Controller Glossary](https://www.faa.gov/air_traffic/publications/atpubs/pcg_html/) — vocabulario comun controlador-piloto. La pagina indica vigencia desde el 9 de julio de 2026, Change 3.
