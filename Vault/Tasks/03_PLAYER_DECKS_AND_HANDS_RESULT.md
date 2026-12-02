# Task 03 — Mazos y manos independientes para PvP

Se completó el núcleo de manos/mazos y su proyección opt-in de solo lectura. El flujo legacy sigue siendo el predeterminado. [La hoja de ruta vigente](../09_ROADMAP_PVP.md) establece PvP online síncrono entre dos humanos; Lab 09 asíncrono queda separado y los informes previos se conservan.

## Archivos y puntos de integración

| Ruta | Cambio |
|---|---|
| `Assets/CardWars/Scripts/Match/MatchDecks.cs` | `MatchDecks.Initialize`, `ShuffleVersion`, `OpeningCards`, `MatchPeriodId(round, period)`, `MatchPeriod` y `MatchHandView`. |
| `Assets/CardWars/Scripts/Match/MatchState.cs` | `MatchState.LastEndedPeriod`; movimiento inmutable desde el frente de cada mazo a su mano. |
| `Assets/CardWars/Scripts/Match/MatchCommandHandler.cs` | `TryEndPeriod`, `GetHandView`, parámetro opcional `ordinaryHandLimit`; usa la misma instantánea y revisión que los comandos. |
| `Assets/CardWars/Scripts/LocalHandPrototype.cs` (+ `.meta`) | Coordinador local opcional; `TogglePerspective`, `EndNextPeriod`, indicador de solo lectura. |
| `Assets/CardWars/Scripts/DeckHandManager.cs` | Referencia opcional `handPrototype`, proyección de `MatchHandView` y reutilización del pool; `IsReadOnlyPrototype` y `BlocksLegacyInput`. |
| `Assets/CardWars/Scripts/CardDisplay.cs`, `CardDrag.cs`, `PhasesSystem.cs` | Asociación `ProjectedInstanceId`, bloqueo de cambios de carta desde previews, de drag y callbacks tardíos, y del inicio/pase de fases legacy en el modo opt-in. |
| `Assets/CardWars/Tests/EditMode/Match/MatchDeckTests.cs` (+ `.meta`) | Ocho casos nuevos, incluidas las dos orientaciones. `MatchDecks.cs` también tiene `.meta` generado por Unity. |

Actualizados: `AGENTS.md`, `Vault/02_DECISIONES.md`, `Vault/06_ESTADO_Y_CONTINUIDAD.md`, `Vault/07_REGLAS_VIGENTES.md`, `Vault/08_REQUISITOS_ACADEMICOS.md`, `Vault/09_ROADMAP_PVP.md`, `Vault/Bitacoras/2026-11-29.md` y este informe. Se preservaron la escena en disco y los cambios previos de Git. Se quitaron solo las dos referencias que Unity regeneró en `CardWars.slnx` durante la validación.

## Propiedad, barajado y ciclo de robo

- Dos listas explícitas de IDs **globales** de catálogo; se rechazan IDs desconocidos y tipos no soportados. En Unity se verifica que el tipo declarado corresponda a su clase concreta. Se aceptan tropas, hechizos y dominios para visualizar; no se aplica una composición ni límite de copias no aprobados. IDs de instancia por asiento e índice de entrada, únicos incluso cuando se repite el ID global, independientes del lado visual y del barajado.
- Versión 1: Fisher–Yates con SplitMix64 y muestreo por rechazo. Una semilla `ulong` (incluido cero) deriva dos flujos mediante constantes XOR por asiento. Las mismas listas ordenadas, semilla y versión reproducen ambos mazos; variar el primero no consume aleatoriedad del segundo. El Inspector del arnés admite una semilla `uint`. Ni la semilla ni el orden de mazo se proyectan a la UI.
- Inicio: hasta cuatro cartas disponibles por jugador. El límite de mano es para el robo ordinario posterior, por lo que un límite menor de cuatro no reduce la mano inicial. Cada fin de Alba y Ocaso habilita un robo por asiento. Con mano llena (tope configurable, ocho por defecto), la carta queda en el mazo; agotarlo no causa daño ni derrota. No se implementó Bounce.
- `TryEndPeriod` es una operación interna del anfitrión: se llama desde código de confianza, nunca mediante un comando de cliente. Solo acepta el período siguiente en la secuencia `1/Alba → 1/Ocaso → 2/Alba …`; rechaza duplicados, eventos atrasados, saltos y estado terminal. Un período aceptado aumenta la revisión una vez, incluso si las dos manos están llenas o los dos mazos vacíos; un rechazo no la altera. Las llamadas deben serializarse (el arnés usa el hilo Unity); el handler conserva los recibos de comandos anteriores. En el futuro la autoridad del ciclo debe invocarlo, no inferir el período de una notificación de UI.
- La proyección contiene las cartas propias, conteo de mazo propio y conteos de mano/mazo rival, junto con identidad propia, bando y revisión. Cambiar de perspectiva es solo para verificar dos asientos humanos en local. Una futura conexión debe derivar el actor de la sesión autenticada y entregar únicamente su vista.

## Verificación

- Unity 6000.3.9f1 por MCP: **0 errores de compilación**, cuatro avisos `CS0067` preexistentes de eventos sin uso en `BoardManager`.
- Edit Mode (`CardWars.Match.EditModeTests`, job `95a177af31ca455798e05983aff826bb`): **17 aprobadas, 0 fallidas, 0 omitidas** (nueve previas y ocho nuevas). Cubren identidad, reproducibilidad, listas cortas/vacías, ambos períodos y duplicados, tope sin pérdida, vistas privadas, entrada inválida, inmutabilidad, terminal y revisión/recibos compartidos.
- Smoke test en Play Mode con objetos transitorios y llamadas programáticas por MCP: legacy inició con cuatro cartas y `DrawCard` lo elevó a cinco. El arnés opt-in se inicializó con dos mazos de seis cartas y el asiento local en `Enemy`: cuatro cartas visibles por asiento, IDs distintos, los mismos cuatro objetos UI reciclados al cambiar de perspectiva, y cinco cartas en ambos asientos tras simular Alba. Se comprobó que `DrawCard` y `SpecificCard` no modificaron el conteo, que el inicio de drag y una liberación obsoleta se bloquearon, y que `AvanzarTurno` dejó el paso en 1. Es una prueba de componentes, no de todo el ciclo: el arnés se inicializó programáticamente en Play Mode y no se verificaron gestos manuales, arranque de una escena ya configurada ni avance de combate legacy. No se guardó ninguna escena ni se hizo build.

## Prueba manual mínima

**Reejecución tras la interrupción de Play Mode:** el montaje temporal completó todas sus comprobaciones. En legacy, el robo pasó de 4 a 5 cartas y `AvanzarTurno` pasó del paso 1 al 2. En la proyección, robo e inyección directos dejaron 4 cartas, el pase dejó el paso en 2 y el inicio de arrastre y la liberación obsoleta quedaron bloqueados. Se reutilizaron los cuatro objetos de UI al cambiar de asiento. Alba y Ocaso llevaron la mano de 4 a 5 y a 6; el siguiente período con el mazo vacío la dejó en 6, y el otro asiento también tenía 6. No se guardó la escena.

1. En una copia local de `SampleScene`, añade un `LocalHandPrototype` a un objeto activo y asígnalo al campo **Hand Prototype** de `Canvas/CardsInHand` (`DeckHandManager`). Conserva sus referencias de catálogo, prefab y pool.
2. Configura **Local Deck Global Ids** con `0,1,2,3,4,5` y **Other Deck Global Ids** con `6,7,8,9,10,11` (IDs globales del catálogo actual). Prueba ambas orientaciones con **Local Side**. Entra en Play: deben verse cuatro cartas y dos cartas restantes del mazo para el asiento inspeccionado.
3. Cambia de perspectiva con **Inspect other human seat** y pulsa **Simulate next period end** dos veces. Cada asiento debe llegar a seis cartas; el siguiente período solo aumenta la revisión. Intenta arrastrar, usar Draw/Pass o inyectar una carta: la proyección y el paso no deben cambiar. Con tope ordinario de cuatro, ambos mazos deben conservar sus dos cartas. Quita la referencia al prototipo para volver al flujo legacy en el siguiente arranque.

**Siguiente incremento:** despliegue transaccional y propiedad de fases (adaptador de reglas y commit conjunto de tablero/mano). Siguen sin definirse maná, peso, presupuestos, composición definitiva, desconexiones y plazos. La conexión entre jugadores y el cierre real por portal pertenecen a incrementos posteriores.
