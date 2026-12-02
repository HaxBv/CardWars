# Estado vigente — transición a PvP síncrono (2026-11-29)

La auditoría Phase 00 es la fotografía técnica de referencia. Los archivos 00–05 del Vault y las bitácoras de septiembre/octubre se conservan como historia, no como instrucciones vigentes. En particular Tropa, RuntimeAbility, AbilityRegistrator y AbilityEffectExecutor pertenecen al diseño anterior.

## Índice técnico (leer solo lo necesario)
- `Documentation/CardWars/SCRIPT_INVENTORY.md`: 43 scripts manuscritos, APIs, miembros y dependencias; wrapper Input System separado.
- `Documentation/CardWars/ARCHITECTURE.md`: sistemas y cobertura de reglas.
- `Documentation/CardWars/GAMEPLAY_FLOW.md`: 20 flujos de ejecución.
- `Documentation/CardWars/SCENES_PREFABS_AND_DATA.md`: SampleScene, prefabs, IDs, animaciones.
- `Documentation/CardWars/ASYNC_MULTIPLAYER_READINESS.md`: puntos de entrada, autoridad y riesgos.
- `Documentation/CardWars/PROJECT_STATUS.md`: estado y limitaciones.
- `Vault/07_REGLAS_VIGENTES.md`: diseño aprobado y pendientes de conciliación.
- `Vault/08_REQUISITOS_ACADEMICOS.md`: resumen de guías 09–13 y adaptación.
- `Vault/09_ROADMAP_PVP.md`: hoja de ruta vigente; sustituye el enfoque de defensor asíncrono de Task 01.

## Dirección aprobada
PvP online por turnos entre dos humanos conectados, con combate automático, matchmaking público, sesiones privadas por código y pruebas locales. Task 01 y el análisis asíncrono de Phase 00 son históricos como dirección del producto; se conservan los informes y los contratos reutilizables. Lab 09 asíncrono sigue siendo una brecha académica separada.

## Baseline observado (auditoría, no prueba en Play Mode)
Unity 6000.3.9f1, SampleScene única escena de build, MCP conectado. Última compilación registrada: 0 errores, 4 CS0067 de eventos sin usar en BoardManager. Consola consultada: 0 errores/advertencias. No UGS SDK instalado. 51 cartas indexadas: 33 tropas, 13 hechizos, 5 dominios. Datos de hechizos/dominios existen, no ruta jugable. Hay mano/mazo compartidos, no mana autoritativo ni manos separadas. Portals emite OnPortalDestroyed sin consumidor de resultado. Daño ligado a Animation Events; ataques normales de slots pueden solaparse. OnDamaged/OnDeath/OnKill aún no despachan habilidades; Execute de TroopInGame existe pero no está conectado al EffectResolver. No se verificó build, Play Mode ni transiciones de animación. ScanOnDeploy.cs usa UnityEditor fuera de Editor: posible problema de build, no confirmado.

## Contraste de apertura (2026-11-29)
- Al abrir la sesión, la última bitácora fechada era la del 2026-10-17 (sin hora registrada). La referencia posterior es la auditoría Phase 00 del 2026-11-29 (sin hora registrada); el último commit de gameplay observado era `788c61d` (`Gameplay50%`), del mismo día a las 18:21:02 (UTC−05:00).
- Las tareas históricas sobre la firma de `RuntimeAbility` y el registro de `AbilityRegistrator`/`AbilityEffectExecutor` están superadas. El flujo actual pasa por `TroopInGame`, `BattleResolver` y `Abilities/AbilityRegistry.cs` (que contiene `EffectResolver`). Los manejadores de OnDamaged/OnDeath/OnKill registran diagnósticos, pero no despachan habilidades.
- Las carpetas del catálogo contienen 33 tropas, 13 hechizos y 5 dominios: la tarea histórica de crear los primeros assets está superada; su integración jugable sigue pendiente para hechizos y dominios.
- Confirmado en `TroopInGame.cs`: Break destruye el escudo y aplica el excedente a la vida. La aprobación posterior confirma el excedente y deja superada la regla previa que lo impedía.

## Decisiones aprobadas tras el plan de base de partida
- [Reglas vigentes](07_REGLAS_VIGENTES.md): victoria inmediata sin empate por primera destrucción del portal rival en orden determinista, cancelación de todo gameplay pendiente, Break con excedente a vida y preservación de todas las pasivas. Documentar y validar cada pasiva antes de migrar combate. La aprobación es de diseño; no cambia el estado de implementación de la auditoría.
- Registro de la aprobación: [bitácora del 2026-11-29](Bitacoras/2026-11-29.md).

## Incremento verificado — Task 02
- `Assets/CardWars/Scripts/Match/` contiene el modelo C# puro de dos jugadores y el validador común de `DeployTroop`, `Pass` y `Choose`. La validación rechaza sin reglas inyectadas; no se conectó a la escena ni se migraron combate, portales o pasivas.
- Unity compiló sin errores y las 9 pruebas Edit Mode del módulo pasaron. APIs, límites y resultados: [Task 02](Tasks/02_MATCH_COMMAND_FOUNDATION_RESULT.md).

## Incremento verificado — Task 03
- Inicialización de mazos independientes, robo por Alba/Ocaso en la revisión del handler y vista propia con conteos rivales. Proyección local opt-in de solo lectura, sin despliegue ni fases reales. **17 pruebas Edit Mode aprobadas**; smoke test programático en Play Mode verificó conteos, separación y reciclaje de cartas visuales. Detalles y pasos manuales en [Task 03](Tasks/03_PLAYER_DECKS_AND_HANDS_RESULT.md).

## Incremento verificado — Task 04
- NGO `2.14.0`, Multiplayer Services `2.5.0` y Multiplayer Play Mode `2.0.2` resueltos. La escena aislada `PvpConnectionTest` pasó la prueba entre tres procesos loopback: contador compartido, límite de dos y reconexión. Vínculo UGS local presente; acceso/entorno cloud sin verificar. El editor principal perdió MCP tras el reload; la escena y el script se compilaron en una copia temporal. Ver [Task 04](Tasks/04_PVP_NETWORK_SETUP_RESULT.md).
- Posteriormente, el usuario reportó que `PvpConnectionTest` funcionó en dos instancias de Multiplayer Play Mode: `2/2`, contador y reconexión. Reiniciar Unity y limpiar la caché específica de Burst resolvió el error observado.

## Incremento local verificado — Task 05
- Tras restablecer MCP, el proyecto principal compiló sin errores y pasó **17/17 Edit Mode** antes y después de implementar `PvpOnlineTest`. El usuario confirmó después dos jugadores autenticados conectados **2/2** por Relay privado en `development`, usando Multiplayer Play Mode en una sola PC. Ver [Task 05](Tasks/05_PVP_ONLINE_PRIVATE_SESSIONS_RESULT.md).

## Incremento local verificado — Task 06
- Autenticación aislada de invitado y usuario/contraseña para `development`, proveedor habilitado según el usuario. Vincular credenciales conserva `PlayerId`; ambas clases de cuenta podrán jugar PvP y guardar progreso por ese identificador. **23/23 Edit Mode** y prueba de escena sin llamadas a UGS. Pendiente la prueba real de cuentas de Task 06. Ver [informe y pasos de prueba](Tasks/06_PVP_AUTHENTICATION_RESULT.md).

## Hito vigente — cierre del 2026-12-02 07:24:41 −05:00

- **Task 09.2 A `IMPLEMENTED`, aceptación parcial `USER_REPORTED`.** `BoardAdmission` fue publicado manualmente en `development`; el arnés de ambos editores, los canjes privados, el rechazo de replay, el HTTP 401 de Private Game Data y la regresión Protected v1 de las cuentas originales funcionaron según el usuario. El canje concurrente tuvo un solo ganador, pero no demuestra un conflicto real de `writeLock`; tampoco está confirmada la causa del rechazo tras 47 s. Ambas instancias cerradas; limpieza remota sin verificar. [Resultado A](Tasks/09_2_A_BACKEND_RESULT.md) · [Checkpoint vigente](10_ACTIVE_CHECKPOINT.md).
- **Próxima acción:** revisar en modo lectura telemetría, políticas efectivas, membresías y registros de prueba en `development`. Con aprobación, ejecutar solo gates sin evidencia: conflicto de lock, expiración/fallos y rechazo del no miembro C con un tercer contexto autenticado. No iniciar B/C ni Task 10; el solapamiento visual del arnés se difiere si no bloquea C.
- **Hitos y arrastre:** [09.1](Tasks/09_1_ONLINE_BOARD_RESULT.md) verificó loopback y desbloqueó el build Windows principal; la aceptación del transporte remoto sigue pendiente. Tasks 05–08 mantienen los checks de redes/credenciales/perfiles y recuperación pública detallados en el checkpoint. Preparación, combate/playback, cierre/reconexión y brecha académica asíncrona permanecen en el [roadmap](09_ROADMAP_PVP.md); diseño en el [GDD](GameDesign/00_GAME_DESIGN_DOCUMENT.md). [Bitácora de cierre](Bitacoras/2026-12-02.md).

## Hito histórico — cierre del 2026-11-30
**Checkpoint activo:** [Task 08: prototipo de matchmaking público operativo en `development` según el usuario](10_ACTIVE_CHECKPOINT.md). Estado **IMPLEMENTED**, con aceptación pendiente. Cuando se autorice, comprobar primero el estado de cualquier sesión anterior y probar Quick Join con una sala privada de prueba activa que debe quedar intacta. Después quedan corte abrupto del host, cancelación durante la creación y reintento tras fallo de limpieza. Los avisos de MPS quedan como deuda técnica en el [informe](Tasks/08_PUBLIC_MATCHMAKING_RESULT.md). Task 09 no se inició.

Task 07: el usuario publicó el lector protegido en `development` y confirmó perfiles Protected independientes para Seat A/B con inventario aprobado, 300 Coins y 3 Universal Packs. El alta automática sigue bloqueada. La copia Default accidental de Seat B se ignora y no se limpia. Ver [Task 07](Tasks/07_PLAYER_PROFILE_CLOUD_SAVE_RESULT.md).

Task 08: el usuario confirmó matchmaking público, Relay/NGO, cancelación, timeout, salida voluntaria, rematch, limpieza y alternancia host/cliente. Logs reportados: **0 membresías remotas y 0 sesiones locales antes de la admisión**, con liberación confirmada. Última regresión local: **32/32 Edit Mode, 6/6 Node**. Ver [informe de Task 08](Tasks/08_PUBLIC_MATCHMAKING_RESULT.md).

**Pendientes anteriores:** Task 05, contador/salida/reunión online en privado y prueba entre redes; Task 06, inicio final con credenciales en ambos asientos; Task 07, autorización, persistencia tras reinicio y concurrencia sin confirmar, con alta automática bloqueada por falta de creación condicional segura. El [checkpoint](10_ACTIVE_CHECKPOINT.md) conserva el detalle.

**Trabajo diferido:** despliegue transaccional, propiedad de fases y validación individual de pasivas antes de migrar combate, según la [hoja de ruta PvP](09_ROADMAP_PVP.md). Lab 09 asíncrono sigue siendo una brecha académica separada.

## Git
main y referencia local origin/main coincidían al auditar. Tropa.cs y Tropa.cs.meta eliminados intencionalmente; troopInfor.zip desapareció durante la auditoría sin causa establecida. No restaurar ni borrar otros archivos. No commit/push automático.

## Pendientes aplazados
WarriorRat duración ThisRound; ZombieQueen invocación; MagicRat transformación temporal; Scorpion3000 dominio/Destroy; SmilingShade OnDamaged/Execute; animaciones especiales; colores adicionales. No implementar por iniciativa propia durante entrega cloud.
