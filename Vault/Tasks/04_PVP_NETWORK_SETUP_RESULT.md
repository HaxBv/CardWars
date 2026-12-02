# Task 04 — Base de red y smoke test PvP

**Conexión local verificada entre procesos independientes.** La escena de prueba ejecuta NGO sobre Unity Transport en loopback. El editor principal perdió su sesión MCP al importar los paquetes; la compilación, validación de referencias y prueba de red finales se realizaron en una copia temporal aislada de la escena y el script, con Unity `6000.3.9f1`.

## Paquetes

| Paquete | Versión resuelta | Tipo |
|---|---|---|
| `com.unity.netcode.gameobjects` | `2.14.0` | Directo |
| `com.unity.services.multiplayer` | `2.5.0` | Directo |
| `com.unity.multiplayer.playmode` | `2.0.2` | Directo |
| `com.unity.services.authentication` | `3.9.0` | Dependencia de Multiplayer Services |
| `com.unity.transport` | `2.7.4` | Dependencia compartida |
| `com.unity.services.core` | `1.19.0` | Transitivo |

Las versiones provienen del registro de Unity y del lock. UPM confirmó los dos primeros trabajos; para Multiplayer Play Mode, el reload interrumpió la consulta del job, pero `manifest.json`, lock y caché confirman `2.0.2`. El resolver elevó Collections `2.6.2 → 2.6.8` por requisito de Multiplayer Services, y Burst `1.8.28 → 1.8.29` por Collections. No se agregaron versiones directas de Authentication/Transport ni SDK standalone Lobby/Relay.

## Escena y archivos

- `Assets/CardWars/Scenes/PvpConnectionTest.unity` y su `.meta`: raíz de prueba con `NetworkManager`, `UnityTransport` y `PvpConnectionSmokeTest`, más cámara y luz direccional. Sin cambios en Build Settings ni en `SampleScene`.
- `Assets/CardWars/Scripts/Networking/PvpConnectionSmokeTest.cs`, meta del script y de carpeta: UI de host/cliente, desconexión, dirección IPv4 loopback y puerto UDP (por defecto `127.0.0.1:7777`), estado y participantes. La aprobación de conexión limita a dos incluyendo el host. El host publica contador y participantes mediante un mensaje fiable y ordenado; el cliente solo aplica mensajes del servidor y no hay un comando de cliente que escriba ese estado. No usa objetos de jugador, ni sincroniza escenas o gameplay.
- `Packages/manifest.json`, `Packages/packages-lock.json` y defaults generados por los paquetes: `Assets/DefaultNetworkPrefabs.asset` + `.meta` (lista vacía) y `ProjectSettings/VirtualProjectsConfig.json` (sin tags). Los cambios previos de Git se preservaron; se retiraron solo las dos referencias de solución que el editor regeneró en esta tarea.
- Documentación: este informe, `Vault/06_ESTADO_Y_CONTINUIDAD.md` y `Vault/Bitacoras/2026-11-29.md`.

## Verificación ejecutada

- `CardWars.Match.EditModeTests`, editor principal antes de instalar: **17 aprobadas, 0 fallidas, 0 omitidas** (job `62d364534581494c95a9f5131f52df60`). El editor principal quedó en Edit Mode y no se abrió ni guardó otra escena allí. No hubo sesión MCP para comprobar la consola o repetir Edit Mode después de instalar todos los paquetes.
- Copia temporal mínima con Unity `6000.3.9f1`, NGO `2.14.0`, Transport `2.7.4` y Collections `2.6.8`: **compilación y build Windows x64 exitosos**. El verificador abrió la escena y confirmó las tres raíces y la referencia de `NetworkManager` a `UnityTransport`. Esto valida la escena y el script; queda por verificar la compilación conjunta del proyecto principal con todos los paquetes.
- Tres procesos del build temporal, `127.0.0.1:27847`: el host y el cliente vieron 2 participantes y contador 1; la llamada a incrementar desde el cliente se rechazó. El tercer proceso recibió el mensaje de sesión llena. El host detectó la salida del cliente (1 participante), el mismo cliente volvió a conectar y ambos vieron 2 participantes y contador 2. La última desconexión dejó 1 participante en el host. Los tres procesos terminaron con código `0`. El primer intento detectó que el lector incluía la cabecera NGO al medir longitud; se corrigió para medir bytes restantes y se repitió la prueba completa.
- La prueba fue programática sobre procesos reales. Queda pendiente la interacción manual con Game View/Multiplayer Play Mode y cualquier prueba de Internet.

## Prueba manual local

1. Abre `Assets/CardWars/Scenes/PvpConnectionTest.unity`. En **Window → Play Mode → Scenarios**, elige **Configure play mode scenarios** y crea un escenario con el editor principal y una instancia de editor adicional; agrega otra si quieres verificar el límite. Entra en Play Mode desde el escenario.
2. En la primera instancia, **Start Host**; en la segunda, **Start Client** con la misma dirección y puerto. Ambos deben mostrar `2/2`. Pulsa **Increment** en el host y comprueba el valor en el cliente; el botón del cliente no debe estar disponible.
3. Intenta entrar desde la tercera instancia y verifica el mensaje de sesión llena. Desconecta el cliente aceptado; el host debe mostrar `1/2`. Conecta de nuevo y verifica `2/2` y el contador vigente. Desconecta y sal de Play Mode. Si otro proceso ya usa `7777`, cambia el puerto en todos los pares.

## Vínculo UGS y siguiente paso para Internet

El editor reportó un `CloudProjectSettings.projectId` no vacío antes de instalar. Eso confirma un vínculo local configurado; acceso al proyecto y existencia de un entorno de pruebas **no se verificaron**. No se inició sesión desde código, ni se crearon sesiones, proyectos o recursos cloud.

1. En Unity Hub, inicia sesión con la cuenta autorizada. En Unity, abre **Edit → Project Settings → Services** y comprueba la organización y el proyecto enlazado con el propietario. Si no hay vínculo válido, selecciona **Link to an existing Unity project** y elige el proyecto autorizado; no crees otro desde el asistente.
2. En el Dashboard del proyecto, confirma con el propietario el entorno de pruebas existente y el acceso a **Authentication** y **Multiplayer Services/Relay**. Para el siguiente prototipo, inicializar `UnityServices.InitializeAsync` con el nombre del entorno y usar `AuthenticationService.Instance.SignInAnonymouslyAsync` con perfiles distintos por instancia de prueba. No se guardan credenciales en código.
3. Flujo posterior, contrastado con el SDK unificado `2.5.0`: crear sala privada con `MultiplayerService.Instance.CreateSessionAsync(new SessionOptions { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork())`, compartir el `Code` y entrar por `JoinSessionByCodeAsync`. Para Quick Join, usar `MatchmakeSessionAsync(QuickJoinOptions, SessionOptions)` con sesión pública compatible, filtros de versión/modo y política explícita de `CreateSession`. Integrar el ciclo de entrada/salida de NGO con el SDK, sin invocar además el arranque directo del smoke test. Probar desde dos redes, con cuentas separadas, en el entorno autorizado.

**Límites:** loopback no atraviesa NAT y no prueba Relay ni matchmaking. El anfitrión autoriza este contador de prueba; la autoridad competitiva y las recompensas requieren validación de servidor. **Siguiente incremento de gameplay:** despliegue transaccional y propiedad de fases; después, sincronización autorizada y vistas privadas por actor según la hoja de ruta.
