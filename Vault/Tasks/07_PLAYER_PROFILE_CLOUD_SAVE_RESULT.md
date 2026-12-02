# Task 07 — Perfil de jugador y Cloud Save

**Validación manual posterior, reportada por el usuario:** Seat A y Seat B cargaron perfiles Protected independientes en `development`; ambos contienen el inventario inicial aprobado, 300 Coins y 3 Universal Packs. La copia Default accidental de Seat B queda ignorada y su limpieza se difiere. Esto no confirma pruebas de autorización, persistencia posterior ni concurrencia. El alta automática permanece bloqueada.

El usuario publicó `GetOrCreateProfile` en `development` y confirmó desde `PvpProfileTest` la respuesta esperada para un jugador sin perfil: `New profile blocked: starter approval and safe initialization required`. Los IDs iniciales ya están aprobados para el prototipo. **El alta automática sigue bloqueada** porque no se encontró una operación soportada que cree la clave solo si no existe. El endpoint publicado permanece de solo lectura; la continuación no hizo escrituras cloud.

## Archivos y SDK

- `CloudCode/GetOrCreateProfile.js` y `CloudCode/GetOrCreateProfile.test.js`: fuente del endpoint y pruebas Node con almacenamiento simulado. La continuación añade `CloudCode/Fixtures/development-player-profile-v1.json` para el aprovisionamiento manual y una prueba de compatibilidad del fixture; no requiere republicar el script.
- `Assets/CardWars/Scripts/Profile/`: `CardWars.Profile.asmdef`, `PlayerProfileReader.cs` (DTO, `ReloadAsync`, invalidación por sesión y errores) y `PlayerProfileTestPanel.cs` (carga explícita y vista de solo lectura).
- `Assets/CardWars/Scenes/PvpProfileTest.unity` vincula el panel de perfil al panel de autenticación existente, que aporta el cierre de sesión y la huella. No se modifica `PvpAuthenticationTest` ni `PvpOnlineTest`.
- `Assets/CardWars/Scripts/Authentication/PlayerAuthentication.cs` expone `SessionRevision` y `PlayerAuthenticationTestPanel.cs` expone su instancia. El lector descarta respuestas de otra identidad o revisión, incluso si se reconecta el mismo jugador. No inicializa otra sesión ni envía un ID al endpoint.
- `Assets/CardWars/Tests/EditMode/Profile/`, `.meta` de los nuevos assets y carpetas, y referencias del IDE generadas por Unity. Se actualizaron las notas de continuidad y bitácora.
- `Packages/manifest.json` y `Packages/packages-lock.json`: Cloud Code **2.10.4** agregado por UPM. Authentication **3.9.0**, Services Core **1.19.0** y Wire **1.5.1** mantuvieron sus versiones. Cloud Save se usa en el servidor con `@unity-services/cloud-save-1.4`, por lo que no se agregó un SDK cliente de Cloud Save.

## Contrato y bloqueo de alta

- `GetOrCreateProfile` recibe **cero parámetros**. Verifica `context.environmentName === 'development'` y obtiene proyecto/jugador del contexto autenticado; lee solo `cardwars_player_profile` mediante `getProtectedItems` con el token de ese jugador. No contiene una operación cloud de escritura. El acceso de este documento corresponde a **Protected Player Data**, no a datos públicos o al almacenamiento por defecto.
- Esquema `1`: nombre neutro `Player`, nivel 1, XP 0, 300 Coins, 0 Essence, trofeos y estadísticas de partidas en 0, tres Universal Packs sin abrir, sin Secrets descubiertos, diez IDs x cuatro copias y un mazo inicial de 40, con capacidad de hasta diez mazos guardados. La edición de nombre queda pendiente; nunca se usa el nombre de login.
- Un documento existente se devuelve sin actualizarlo. Una versión desconocida devuelve `unsupported_schema`, y un documento v1 inválido devuelve `invalid_profile`. Si no existe devuelve `initialization_blocked`. El flujo con un almacén atómico simulado prueba que el candidato se concede una sola vez, pero no aporta esa garantía en UGS.
- Los [write locks de Cloud Save](https://docs.unity.com/en-us/cloud-save/concepts/write-locks) comprueban una revisión existente. La [API publicada](https://services.docs.unity.com/cloud-save/v1/) documenta que omitir el lock permite sobrescribir, y una escritura batch atómica no es una condición de ausencia. **No se estableció una primitiva cloud soportada de `createIfAbsent` para este documento.** Antes de habilitar altas, verificar una garantía distribuida y duradera compatible con la persistencia protegida; no sustituirla por un mutex local o por lectura seguida de upsert.
- El [ejemplo oficial con el trigger `signed-up`](https://docs.unity.com/en-us/cloud-code/latest/triggers/tutorials/use-cases/initialize-new-players) lee y después escribe sin condición de ausencia. El [servicio de Triggers puede reintentar](https://docs.unity.com/en-us/triggers/failure-handling) tras timeouts o fallos internos. Un trigger, migrar a un módulo de Cloud Code o guardar un marcador separado con otro upsert no resuelve la carrera ni el caso de respuesta perdida. Un write lock sobre un documento preexistente sí protege una transición posterior, pero no crea automáticamente ese primer documento.
- Un futuro almacén transaccional podría garantizar una inserción única por `(proyecto, entorno, PlayerId)`. Si Cloud Save sigue siendo la fuente autoritativa, un registro de concesión externo por sí solo no hace atómica la escritura del perfil: una caída entre ambas operaciones exige reconciliación, y todos los escritores tendrían que respetar el mismo protocolo para impedir que una inicialización atrasada reemplace progreso. No se incorporó infraestructura externa.

### Mazo inicial aprobado para el prototipo

IDs **globales**, leídos del `CardsByID` real en Unity. Son tropas Common/Rare elegibles; ninguna es Secret, Token ni Divine Ascended. El usuario aprobó cuatro copias por ID. El fixture contiene las 40 cartas y todos los valores de bienvenida en un único documento.

| ID | Carta | Rareza |
|---:|---|---|
| 0 | BaseballPlayer | Rare |
| 2 | CrystallizingStone | Common |
| 3 | Builder | Rare |
| 4 | Canon | Common |
| 5 | Catapult | Rare |
| 6 | Chef | Common |
| 10 | FlyingRider | Common |
| 12 | JellyMonster | Common |
| 22 | SlimeBlob | Common |
| 29 | WoodenStatue | Common |

## Verificación realizada

- Proyecto principal Unity **6000.3.9f1**: compilación sin errores; el primer refresh mostró los cuatro `CS0067` conocidos de `BoardManager`, y la consulta tras el refresh final no mostró avisos ni errores. **27/27 Edit Mode** (23 de regresión y cuatro de perfil; job `42da6c14ca9f4f819097b12bbd1d4102`). El lector se probó sin autenticación, con expiración, errores/reintento, esquema no soportado y respuestas atrasadas tras cambio de jugador o revisión.
- Regresión de esta continuación: **27/27 Edit Mode** (job `1faad58626f64c60a0c1dfc657817acd`) y **6/6 Node** con `node --test CloudCode/GetOrCreateProfile.test.js`. La prueba nueva comprueba que la plantilla manual coincide con el mazo aprobado y que el lector la devuelve sin intentar escribir. La prueba de concurrencia usa un almacén atómico simulado.
- Play Mode en `PvpProfileTest`: tres raíces, vínculo al panel de autenticación, carga rechazada sin sesión, perfil vacío y UGS `Uninitialized`. El editor volvió a Edit Mode con `PvpAuthenticationTest` abierta.
- **Evidencia de Task 06 registrada según el usuario:** creación y recuperación de invitado incluso tras reiniciar; creación de cuenta registrada; login inválido, registro duplicado y vinculación con nombre ocupado rechazados sin sustituir al invitado; vinculación correcta conservando huella. El login final correcto con credenciales para ambos asientos sigue sin confirmarse.
- **Confirmado por el usuario:** publicación en `development` y lectura de la respuesta esperada para una cuenta sin documento. **Pendiente:** aprovisionamiento de la primera cuenta desechable, lectura de un perfil persistido y verificación de permisos efectivos entre cuentas. La concurrencia de alta automática sigue sin habilitarse ni probarse en UGS.

## Aprovisionamiento manual en `development`

1. Elige una cuenta de prueba **nueva, desechable y dedicada** en el proyecto y entorno **development**. Designa un solo operador autorizado y confirma que ningún otro operador, script o trigger escribirá la clave para esa cuenta durante la prueba. Si no puedes garantizar esa exclusividad, detente. Conserva `GetOrCreateProfile` de solo lectura.
2. En Unity Dashboard abre **Player Management → jugador de prueba → State → Cloud Save → Player Data** y selecciona **Access class: Protected**. Verifica en privado que sea el jugador y entorno correctos. Busca `cardwars_player_profile`. **Si la clave ya existe, si hay progreso previo o si hay duda, detente**: no edites, borres ni restablezcas nada.
3. Recarga la tabla y verifica otra vez que la clave siga ausente. En **Add Key Value Pairs**, introduce `cardwars_player_profile` y pega el contenido completo de [la plantilla v1](../../CloudCode/Fixtures/development-player-profile-v1.json) como **objeto JSON**, sin envolverlo en comillas. Confirma **Protected** y pulsa **Save** una sola vez. [Unity documenta que ese botón sobrescribe si la clave ya existe](https://docs.unity.com/en-us/services/player-management/view-edit-cloud-save-data); la seguridad de este procedimiento depende del aislamiento del operador y la cuenta, no de una condición atómica del Dashboard. Si la respuesta es ambigua o hay timeout, vuelve a la tabla para verificar; no repitas el guardado a ciegas. Si no puedes confirmar el resultado, deja la cuenta sin más escrituras.
4. Comprueba en **Protected** que hay un solo documento v1. En `PvpProfileTest`, autentica esa cuenta y pulsa **Load / Reload profile**: nivel 1, XP 0, 300 Coins, 0 Essence, trofeos y estadísticas en 0, 3 Universal Packs, 10 IDs y 40 copias, mazo de 40. Recarga desde una o dos instancias y verifica que los valores y la fecha de modificación no cambian. Tras salir, la vista debe quedar vacía. Comprueba con otro jugador de prueba que la lectura no muestra el perfil del primero. No captures ni registres credenciales o IDs completos.
5. Como comprobación de permisos separada, usa una clave desechable ajena al progreso para verificar que un cliente no puede escribir en Protected ni leer la clave protegida de otro jugador. No añadas un endpoint de escritura al juego. La prueba de dos cargas en el paso anterior solo valida lecturas, no la concurrencia de un alta automática.
