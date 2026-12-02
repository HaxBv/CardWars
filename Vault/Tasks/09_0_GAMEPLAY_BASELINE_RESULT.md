# Task 09.0 — Baseline de gameplay local y viabilidad del tablero online

**Estado:** 09.0 `COMPLETED`. Alcance: caracterización del gameplay existente y estudio del SDK. La implementación de 09.1 y la validación online están `NOT_STARTED` / `NOT_RUN`. Se trabajó con Unity **6000.3.9f1**, MPS **2.5.0**, NGO **2.14.0** y Transport **2.7.4**. No se guardó ninguna escena ni se hicieron cambios de scripts, paquetes, build settings ni servicios.

## Baseline de `SampleScene`

**Inspección Edit Mode de la escena cargada:** 23 raíces, índice de build 0 y única escena habilitada. Se enumeraron las instancias de `LandLane` y `Portals`, y se comprobaron referencias reales, no solo nombres en YAML:

| Carriles | Terreno serializado | Verificación |
|---|---|---|
| 1–2 | `Highground` (Heights) | IDs exactos, referencias de slots y anclajes válidas |
| 3–6 | `Land` | IDs exactos, referencias de slots y anclajes válidas |
| 7–8 | `Aquatic` (Water) | IDs exactos, referencias de slots y anclajes válidas |

En total **32 transforms de slot distintos** (dos por lado en cada carril, hijos del carril) y **16 puntos de ataque distintos** (uno por lado atacante/carril). En todos los carriles el atacante legacy aliado apunta a `PortalPlayer2` y el enemigo a `PortalPlayer1`. Cada portal tiene su label TMP vinculado; `MaxHealth=50` es un dato del modo local, no decisión de balance para online. Los ocho carriles tienen prefab y contenedor de tropas. El catálogo cargado tiene 51 cartas globales.

**`LOCAL_TESTED` — Play Mode programático, sin guardar.** Se invocaron las acciones ya conectadas a los botones de robo/pase y el método de colocación legacy con instancias temporales del catálogo. El editor no avanzaba frames en segundo plano al principio; se activó `Application.runInBackground` durante la prueba y se restauró a `false` antes de salir. La escena no contenía `NetworkManager` activo y UGS permaneció `Uninitialized`.

| Caso | Resultado observado |
|---|---|
| Arranque tras completar la transición inicial | Ronda 1/Alba, paso 1 de tropas con prioridad sorteada `Player2`; cuatro cartas en la mano legacy; ambos portales 50 HP y 3 escudos. |
| Botón `DrawCard` | Mano 4→5. |
| Terreno y ocupación | Canon admitido por el predicado en Land y rechazado en Heights/Water; intento real en Heights rechazado. Flying Rider permitido por el predicado en Heights y Demolition Turtle en Water. Canon y Wooden Statue ocuparon los dos slots aliados del carril 3; tercer intento rechazado. Un Canon posterior ocupó el primer slot enemigo de Land 6. |
| Botón `AvanzarTurno` en Alba | Pasos 1/2: tropas Player2→Player1. Pasos 3/4: hechizos/dominios Player2→Player1. Paso 5 inició el combate automático. |
| Combate y final de Alba | Log de impacto real de Canon; `PortalPlayer2` 50→47, `PortalPlayer1` 50, ambos conservan 3 escudos. Mano 5→6, Ocaso paso 1 con prioridad Player2. |
| Ocaso y alternancia | Conservó orden Player2→Player1 en ambas preparaciones. Los dos Canon aplicaron 3 de daño a sus respectivos portales rivales; P1=47, P2=44. Mano 6→7 y transición a ronda 2/Alba, paso 1 con prioridad Player1. |

La consola registró un **error no bloqueante** del material `Shader Graphs_SG_TroopOutline` (`TroopDisplay.cs:120`): `_TexelSize`/`_ST` impiden el batching de ese material en 2D SRP Batcher. El caso de gameplay terminó; conservar como deuda de rendimiento/presentación, sin atribuirlo a un cambio de 09.0. El editor quedó en Edit Mode con `PvpMatchmakingTest` reabierta.

**`LOCAL_TESTED` — Edit Mode:** Unity Test Runner, filtro de grupo `CardWars.*`, job `192673a60902474aa759ccb128aca0dc`: **32 aprobadas, 0 fallidas, 0 omitidas**. Los checks de escena/Play Mode anteriores fueron programáticos y no forman parte de ese total. No se probó arrastre manual, el caso de segundo slot aislado, orientación online, paridad detallada de pasivas/clips, build del proyecto completo, Node ni UGS en esta ejecución. El SHA de `git hash-object Assets/CardWars/Scenes/SampleScene.unity` permaneció `b24fc2c1c9a256e165d2eeb879e5932ed8d078aa`.

## Viabilidad del vínculo de identidad

**Hallazgo de inspección de paquetes instalados y reflexión de API, no prueba en vivo:** el flujo estándar permite verificar *por separado* miembros de sesión y conexiones, pero no ofrece un puente público y verificable de `PlayerId` a `ClientId` NGO.

| API / implementación inspeccionada | Qué demuestra y qué no |
|---|---|
| MPS `IReadOnlyPlayer` / `Player` / `NetworkModule` | MPS expone `Id` y `AllocationId` del miembro; el módulo Relay inicia el handler y luego asigna el valor de allocation al jugador local. `IPlayer.SetAllocationId` es accesible; este campo de sesión no es por sí solo una prueba del remitente de un paquete NGO. |
| MPS `GameObjectsNetcodeNetworkHandler.SetupRelay` / `NetworkManagerSession` | Configura Relay sobre `NetworkManager.Singleton` y arranca host/cliente; no entrega un roster autenticado por conexión. `WithNetworkHandler` personaliza el inicio, no acredita identidad remota por sí mismo. |
| NGO `ConnectionApprovalRequest` | Proporciona `ClientNetworkId` y `Payload`; el payload viene del par. Un `PlayerId`, código de sala, etiqueta Seat A/B u orden de conexión no son prueba. El arnés actual tiene aprobación de NGO desactivada. |
| NGO `UnityTransport.GetEndpoint` → UTP `NetworkDriver.GetRemoteEndpoint` | En modo Relay retorna el endpoint del **servidor Relay**. UTP usa las allocations internamente en `RelayLayer`; su representación interna no es una API de admisión. No usar un join por endpoint, reflexión de internals, ni un `AllocationId` declarado por el par. |

**Implicación para 09.1:** usar un verificador de admisión inyectable y un fixture exclusivamente en loopback. Para remoto hace falta una prueba emitida por un componente confiable que valide autenticación y pertenencia a la sesión, tenga vencimiento/uso único y se ligue al desafío de la conexión y al contexto sesión/partida. Si MPS inicia NGO antes de que la aplicación tenga disponible esa prueba, el par puede estar conectado a transporte provisionalmente, pero sin asiento, carga ni datos hasta verificarlo. No pasar tokens de Authentication al otro cliente. Revisar el mecanismo concreto y probar duplicados/replay/cambio de identidad en `development` cuando esté autorizado. El enlace remoto y una prueba integral de su seguridad quedan pendientes; verificar identidad tampoco convierte al host en autoridad competitiva.

## Carga sincronizada y presentación

- **Factible por API, no ejecutada en dos pares:** `NetworkSceneManager.LoadScene(string, LoadSceneMode)` es invocado por la autoridad y requiere `EnableSceneManagement` **antes** del arranque y la escena incluida en build settings. `OnLoadEventCompleted` informa clientes completados/expirados. En el flujo actual `PvpOnlineSessionController.Awake` desactiva scene management y Build Settings contiene solo `SampleScene`, así que no se puede llamar directamente en ese arnés tal como está.
- **Abordaje 09.1:** conservar un root con el mismo `NetworkManager`, `UnityTransport` y dueño del handle MPS; NGO preserva un manager raíz mediante `DontDestroyOnLoad`. Habilitar scene management en ambos extremos del flujo opt-in antes de iniciar NGO; con ambos asientos vinculados, el host ordena una carga **aditiva** de la escena de tablero de prueba. Mantener el dueño activo: `PvpOnlineSessionController.OnDisable` cancela o inicia salida de la sesión. Comprobar conservación del manager, membresía y enlace tras cargar y descargar. No reiniciar transporte. Si la integración nativa falla, evaluar carga aditiva explícita con mensajes fiables y ACK; no combinar ambos mecanismos para una transición.
- **Barrera:** la finalización de escena NGO acredita carga, no disponibilidad de vistas. Aceptar `BoardReady` una vez tras verificar el mismo `matchId/epoch`, layout, dependencias y dos ACK autenticados. Impedir ACK de remitentes no vinculados, duplicados y atrasados. Ante fallo previo a Ready, invalidar la carga y volver al estado seguro de sesión o usar su limpieza existente; la reconexión a partida pertenece a Task 12.
- **Reutilizar en 09:** geometría/sprites/colliders y transforms serializados de `LandLane`, anclajes de slots y ataques, visuales de portales y labels TMP mediante un adaptador de vista; cámara e iluminación según la escena. Presentar ambos puntos de vista con marcadores de fixture y `Seat/LaneId/Slot` canónicos. `LandLane` mezcla layout con colocación y `Portals` inicializa y muta salud/escudos: no activar esas rutas para pintar el tablero. `TroopDisplay`/`TroopStatIndicator` son reutilizables como presentación de unidades en tareas posteriores, sin suscriptores de combate en 09; `CardDisplay` y la UI de mano quedan para 10. `BoardManager`, `DeckHandManager`, `CardDrag`, `PhasesSystem`, `SelectionManager`, `TroopInGame`, `CombatManager` y `BattleResolver` no deben arrancar como lógica en la escena online de 09. No duplicar singletons ni cambiar `SampleScene`.

## Cierre y próximo paso

La [hoja de ruta](../09_ROADMAP_PVP.md) y el [plan](09_GAMEPLAY_INTEGRATION.md) separan 09 tablero/admisión/carga, 10 preparación, 11 combate y 12 terminación/reconexión. Los pendientes anteriores y los dos avisos `StopAsync` quedan en el [checkpoint](../10_ACTIVE_CHECKPOINT.md), incluida la aceptación en vivo de Task 08 y la deuda de build. Este baseline no aporta evidencias nuevas de publicación, membresía o pruebas de Task 08.

**Con autorización para 09.1**, empezar por dos procesos loopback con fixture de admisión, tablero de vista aditivo y dos perspectivas, y comprobar carga desigual, ACK duplicado/obsoleto, tercero, versión distinta, corte previo a Ready y un único `BoardReady`. La aprobación de una prueba confiable de identidad es condición para la aceptación remota, no para esta iteración local. Se detuvo el trabajo al terminar 09.0.
