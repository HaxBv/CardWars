# Task 02 — Base de comandos de partida

**Resultado:** implementado y verificado el primer incremento en C# puro. El módulo aún no tiene un proveedor de reglas de producción ni está conectado a la escena jugable.

## Archivos y API pública

| Archivo | Contenido |
|---|---|
| `Assets/CardWars/Scripts/Match/CardWars.Match.asmdef` | Ensamblado `CardWars.Match`, sin referencias al motor. |
| `Assets/CardWars/Scripts/Match/MatchState.cs` | `MatchState(matchId, first, second, turn, revision)` y `FindPlayer(actorId)`; `MatchPlayer` (`ActorId`, `Side`, `Deck`, `Hand`, `Played`); `MatchCard` (`InstanceId`, `GlobalCardId`, `OwnerActorId`, `Kind`); `MatchTurn` (`Phase`, `ActiveActorId`, `PendingChoice`); `MatchChoice` (`RequestId`, `OwnerActorId`, `OptionIds`) y enums propios de fase, bando y tipo de carta. |
| `Assets/CardWars/Scripts/Match/MatchCommands.cs` | `MatchAction.DeployTroop(cardInstanceId, laneId, slot)`, `Pass()` y `Choose(requestId, optionId)`; `MatchCommand(matchId, expectedRevision, idempotencyKey, action)`; `MatchCommandResult` (`Accepted`, `Rejection`, `Revision`) y enums de acción y rechazo. |
| `Assets/CardWars/Scripts/Match/MatchCommandHandler.cs` | `MatchCommandHandler(state, rules)`, `State`, `GetLegalActions(actorId)`, `TryApply(actorId, command)`; `IMatchCommandRules.TryPlan(state, actor, action, out nextTurn)` como punto de integración. |
| `Assets/CardWars/Tests/EditMode/Match/CardWars.Match.EditModeTests.asmdef`, `MatchCommandTests.cs` | Suite Edit Mode aislada, con `FixtureRules` de prueba. |

Unity generó los `.meta` de los seis archivos Unity y de las cuatro carpetas nuevas (`Scripts/Match`, `Tests`, `Tests/EditMode` y `Tests/EditMode/Match`). También se actualizan la nota de continuidad, la bitácora del 2026-11-29 y este resultado.

## Validación implementada y punto de integración

- Las instantáneas contienen dos actores con bandos distintos y zonas de solo lectura. Cada copia usa un ID de instancia único en la partida, aunque comparta ID de catálogo con otras copias. Las instancias no tienen niveles, XP ni escalado por cuenta. `MatchState` contiene ambas manos: se reserva al anfitrión de confianza, no se entrega directamente a clientes.
- El contexto de ejecución suministra al actor; el comando de despliegue solo indica carril/slot del lado propio. `TryApply` valida partida, actor, revisión, fase, propiedad y zona de la carta, tipo de tropa y límites básicos de carril/slot. Una elección bloquea pase/despliegue y solo su dueño puede responder por ID de solicitud y opción; puede ser un actor distinto del activo, incluso durante combate.
- `GetLegalActions` y `TryApply` comparten predicados. No hay aceptación sin `TryPlan`. Un despliegue aceptado mueve la carta de `Hand` a `Played` en la nueva instantánea; aquí `Played` registra consumo, no ocupación de tablero. Un rechazo conserva la instantánea y no reserva la clave. Los recibos de éxito se guardan en memoria por partida (instancia del handler), actor y clave: un reintento idéntico devuelve el recibo original; una clave usada con otro contenido o revisión se rechaza. El anfitrión debe serializar llamadas; no hay persistencia de recibos ni concurrencia distribuida.
- `IMatchCommandRules.TryPlan` es una consulta sin efectos para una revisión fija. El futuro adaptador debe comprobar terreno, Team, ocupación, recursos, validez actual de opciones y transición de fase; si falta una regla aplicable, devuelve `false`. Antes de cablear despliegue real, se necesita un plan de colocación explícito y un punto que confirme ocupación, consumo y costes juntos; devolver solo `MatchTurn` no realiza ese commit. `FixtureRules` usa colocaciones y transiciones arbitrarias exclusivamente en tests.
- `Finished` bloquea acciones nuevas y no expone acciones legales. Este incremento no determina el ganador ni cancela colas reales. La futura resolución debe terminar en la primera destrucción del portal rival en orden determinista, sin empate y cancelando lo pendiente; Break y las pasivas no se migraron.

**Decisiones pendientes de integración:** conservar la política indicada en Task 02 para el futuro robo (cuatro iniciales, uno al fin de cada período, tope ordinario configurable de ocho, sin robo con mazo vacío, Bounce puede exceder el tope y sin tope total de mazo por ahora). Los límites de copias por rareza del prototipo son datos de prueba configurables, no reglas de construcción definitivas. Quedan por resolver maná, peso, presupuesto de acciones y resultado por plazo agotado. La victoria por portal ya está decidida en `07_REGLAS_VIGENTES.md`. Antes de migrar combate, documentar y validar cada pasiva individualmente.

## Verificación

- Unity `6000.3.9f1` por MCP: solicitud de recompilación y recarga de dominio completadas; **0 errores de compilación**. Cuatro `CS0067` conocidos por eventos sin uso en `BoardManager`; además se observó un aviso de WebSocket de MCP no inicializado, ajeno al código compilado. Antes de compilar, la consola ya tenía un aviso sobre el archivo ausente `troopInfor.zip`.
- Edit Mode, ensamblado `CardWars.Match.EditModeTests`, job `097de14e6b9f43ad858d78120cbf6192`: **9 aprobadas, 0 fallidas, 0 omitidas**. Cubren aislamiento y propiedad de zonas, unicidad de IDs, copia de entradas, actor/fase/partida/revisión, elección pendiente y su dueño, terminal, ausencia de reglas, reintento y reutilización de claves, y concordancia entre enumeración y aplicación.
- No se ejecutaron Play Mode, build, validación de combate ni pruebas de red/cloud. `SampleScene.unity`, las eliminaciones previas y los demás cambios ajenos se preservaron. Unity regeneró dos referencias temporales en `CardWars.slnx`; se quitaron esas dos líneas para dejar la solución fuera del cambio. Sin commits.

**Siguiente incremento propuesto:** inicializar las dos zonas de mano y mazo desde un coordinador local usando las reglas aprobadas de robo, y hacer que `DeckHandManager` proyecte solo la mano propia. Mantener el despliegue real deshabilitado en el nuevo camino hasta contar con el adaptador transaccional de colocación. Detenerse para revisión antes de integrar.
