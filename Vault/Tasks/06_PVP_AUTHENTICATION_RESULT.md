# Task 06 — Autenticación de jugadores PvP

**Implementación y validación local completas.** Unity `6000.3.9f1` recompiló el proyecto principal sin errores; pasaron **23/23 pruebas Edit Mode**. La prueba en vivo de cuentas de Task 06 queda para el usuario, con credenciales de prueba introducidas en privado.

## Archivos y API

| Ruta | Contenido |
|---|---|
| `Assets/CardWars/Scripts/Authentication/CardWars.Authentication.asmdef` | Ensamblado que referencia los SDK instalados de Authentication y Services Core. |
| `Assets/CardWars/Scripts/Authentication/PlayerAuthentication.cs` | `PlayerAuthentication.ExecuteAsync`, `ValidPassword`, estado de sesión (`Authorized`, `Expired`, `HasCachedSession`, `Busy`), `Kind`, `Fingerprint` y `PlayerId` para integraciones de confianza; interfaz `IPlayerAuthBackend` para pruebas. |
| `Assets/CardWars/Scripts/Authentication/UnityPlayerAuthBackend.cs` | Inicialización única en `development`, perfil fijo durante la ejecución y adaptador de los métodos nativos de Unity. |
| `Assets/CardWars/Scripts/Authentication/PlayerAuthenticationTestPanel.cs` | Panel aislado con selección de asiento, credenciales en campos enmascarados y limpieza de entradas después de cada envío. |
| `Assets/CardWars/Scenes/PvpAuthenticationTest.unity` | Escena de prueba con panel `Development Authentication Test`, cámara y luz direccional. |
| `Assets/CardWars/Tests/EditMode/Authentication/` | `CardWars.Authentication.EditModeTests.asmdef` y `PlayerAuthenticationTests.cs` con seis casos y un backend simulado. |

Los assets y carpetas nuevos incluyen sus `.meta`. Unity también reflejó los dos ensamblados de autenticación en `CardWars.slnx`. Se preservaron las escenas y scripts de red existentes, las reglas del juego, los ajustes de build y las dependencias del proyecto.

## Identidad y sesión

- El prototipo usa Authentication **3.9.0** y Services Core **1.19.0**. Entorno `development` y proveedor **Username & Password** confirmados por el usuario. No se modificó el Dashboard. Referencia: [documentación oficial del proveedor](https://docs.unity.com/en-us/authentication/platform-signin/username-password).
- **Continue as Guest** permite crear una identidad solo cuando no hay sesión guardada. **Resume session** usa `SignInAnonymouslyAsync` con `CreateAccount = false`; el SDK puede recuperar tanto una cuenta invitada como una registrada. `GetPlayerInfoAsync` distingue cuentas por `Username` e identidades vinculadas. Si la consulta falla, se muestra tipo desconocido y se puede reintentar la consulta.
- Registro e inicio usan `SignUpWithUsernamePasswordAsync` y `SignInWithUsernamePasswordAsync`. **Link Account** usa `AddUsernamePasswordAsync` sobre el invitado autenticado y compara internamente el `PlayerId` antes y después. Una colisión no dispara registro, fusión ni reemplazo automático. La UI muestra una huella corta, no el identificador completo ni los tokens.
- **Sign Out** conserva la sesión local con `SignOut(false)`; solo un acto explícito la reanuda. Para borrar una sesión guardada o permitir que otro inicio/registro la sustituya se exige confirmación, incluso cuando aún no se conoce el tipo de cuenta guardada. Borrar la única sesión de un invitado sin vínculo puede hacerlo irrecuperable. Seat A/B (`cw-auth-a`, `cw-auth-b`) son perfiles de prueba; cambiar de perfil exige reiniciar Play Mode, sin borrar la sesión anterior.
- Ambas clases de cuenta podrán jugar PvP y conservar progreso por `PlayerId`. Task 06 no conecta aún esta API a Relay ni implementa Cloud Save, recuperación de contraseña, progreso o matchmaking.

## Pruebas realizadas

- Recompilación y recarga de dominio en el proyecto principal; sin errores de compilación. La consola no mostró errores ni avisos tras la recompilación de la reanudación.
- Edit Mode, job `63e076ed88e14303bf7ce92cfd9efb52`: **23 aprobadas, 0 fallidas, 0 omitidas** (17 de Match y 6 nuevas de autenticación). El backend simulado cubrió validación sin inicializar servicios, reanudación sin crear cuenta, enlace y colisión preservando identidad, rechazo ante un ID cambiado, consentimiento de caché, prevención de envíos simultáneos y expiración.
- Play Mode en el proyecto principal: verificadas las tres raíces, cámara, luz, panel y entorno serializado `development`. Se comprobó el estado inicial sin sesión, el rechazo de usuario vacío, contraseña débil y `production`, y el vaciado de los campos tras enviar. UGS permaneció `Uninitialized` y no se hicieron peticiones. Unity quedó en Edit Mode con `PvpOnlineTest` nuevamente abierta.
- **Task 05, evidencia reportada por el usuario:** dos identidades autenticadas conectaron **2/2** por Relay privado en `development` mediante Multiplayer Play Mode en una sola PC. No se confirmó conexión entre redes distintas ni se agregan resultados de contador o salida online.
- **Pendiente en Task 06:** credenciales y creación, vinculación o reanudación reales contra UGS. No se automatizaron altas ni cambios de cuenta.

## Prueba manual en `development`

1. Abre `PvpAuthenticationTest` y usa dos instancias de Multiplayer Play Mode, o dos ejecuciones separadas con **Seat A** y **Seat B**. Introduce los datos desechables solo en Game View y fuera de cualquier captura. Si un asiento ya tiene una sesión, usa **Resume session** para identificarla antes de decidir si borrarla.
2. En A, pulsa **Continue as Guest** en un perfil sin sesión guardada y anota su huella. Pulsa **Sign Out**, comprueba que siga sin sesión activa hasta pulsar **Resume session**, y compara la huella.
3. En B, con perfil sin sesión guardada, usa **Register** para una cuenta de prueba nueva. Comprueba estado `Registered` y huella distinta de A. Cierra sesión e intenta iniciar con contraseña errónea; no debe autenticarse ni reemplazar la sesión guardada. Vuelve a iniciar con la contraseña correcta.
4. En A todavía como invitado, intenta **Link Account** con el usuario ocupado de B y comprueba que se rechace sin cambiar estado `Guest` ni huella de A. Enlaza A con otro usuario disponible y confirma que pase a `Registered` con la **misma** huella. Cierra sesión, inicia con esas credenciales (confirma la sustitución de la sesión guardada si corresponde) y vuelve a comparar. Cierra ambas sesiones al finalizar.

**Siguiente incremento recomendado:** tras verificar estos flujos reales, diseñar el perfil y Cloud Save por `PlayerId` para ambas clases de cuenta. Aplicar la integración de autenticación a los servicios PvP en una tarea posterior.
