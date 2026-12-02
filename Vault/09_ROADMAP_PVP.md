# Hoja de ruta vigente — PvP síncrono

PvP online por turnos entre dos humanos conectados, con decisiones propias de preparación y combate automático, inspirado en Plants vs. Zombies Heroes. Requeridos: matchmaking público, salas privadas por código compartible y pruebas locales. El plan de defensor automático/mazo offline de Task 01 y la ruta asíncrona descrita en Phase 00 se conservan como historia, no como dirección del producto. Lab 09 sigue siendo una brecha académica separada.

## Integración aprobada

| Tarea | Alcance y límite |
|---|---|
| **09 — Tablero online** | Admisión autenticada, actor→asiento, carga sincronizada, barrera de preparación y presentación relativa de tablero. [09.0](Tasks/09_0_GAMEPLAY_BASELINE_RESULT.md) establece el baseline y el límite del SDK. [09.1](Tasks/09_GAMEPLAY_INTEGRATION.md) queda por autorizar. No incluye reglas de partida. |
| **10 — Preparación** | Mazos, manos, mulligan, maná, peso, despliegue, comandos y propiedad de fases/prioridad. Reusar los contratos de Tasks 02/03; commit transaccional y proyecciones privadas. Las fases pueden detenerse en la frontera de combate. |
| **11 — Combate** | Simulación determinista, pasivas, triggers, estados y playback. Validación individual de paridad antes de migrar; las reglas de preparación son de Task 10, los efectos de combate y sus reacciones son de Task 11. Entregar impactos/señales lógicas y una frontera que permita detener la resolución; no adjudicar el resultado de partida aquí. |
| **12 — Cierre y recuperación** | Terminación, victoria/derrota, rendición y reconexión; consumir los impactos ordenados y cancelar trabajo pendiente ante el primer portal destruido. Aceptación integrada de partidas completas público/privado. La limpieza de una transición que falla antes de Ready pertenece a Task 09; no equivale a reanudar una partida. |

Progresión competitiva, ranking, LiveOps y Analytics quedan para tareas posteriores. No se autoriza ninguna de ellas por este orden.

La autoridad del anfitrión puede servir para probar la conexión y el prototipo; no certifica resultados competitivos ni recompensas. Los recursos, plazos de decisión y política general de desconexión ya tienen base en el [GDD](GameDesign/00_GAME_DESIGN_DOCUMENT.md); quedan abiertos los casos límite y la capacidad técnica de reconexión. Las reglas de combate vigentes se conservan en [07_REGLAS_VIGENTES.md](07_REGLAS_VIGENTES.md).

**Base y evidencia:** Tasks 02/03 entregaron el contrato de comandos y proyección local de manos. Tasks 04–08 aportaron loopback, Relay privado, autenticación, lector Protected y Quick Join público. Invitados y cuentas registradas comparten el contrato por `PlayerId`; vincular conserva el ID. La lectura de perfil y la conexión privada 2/2 en una PC son `USER_REPORTED`; no validan admisión de envío NGO, escritura ni integridad competitiva.

**Validaciones anteriores:** Task 08 sigue abierta: aislamiento público/privado y corte abrupto del host con limpieza y rematch; además cancelación en creación y reintento tras fallo de limpieza. Se conservan los dos avisos de MPS y pendientes de Tasks 05–07 (incluida alta automática Protected bloqueada) en el [checkpoint](10_ACTIVE_CHECKPOINT.md). Los plazos del arnés no son temporizadores de partida.
