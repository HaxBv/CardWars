# Instalar las instrucciones de Card Wars

1. Guarda una copia de los dos comandos actuales de `.opencode/commands/` si quieres conservarlos aparte.
2. Extrae este ZIP directamente en la raíz de CardWars (la carpeta con Assets y Packages). No crees una carpeta adicional con el nombre del ZIP.
3. Acepta reemplazar únicamente `.opencode/commands/AbrirSesion.md` y `CerrarSesion.md`. Los demás archivos son nuevos según el ZIP inspeccionado. Si ya existe AGENTS.md u otro archivo con el mismo nombre, compara antes de reemplazar.
4. Conserva Documentation/CardWars, Vault/00–05, Bitacoras, node_modules y todos los archivos del juego. El paquete no incluye ni modifica código Unity.
5. Abre una sesión nueva de OpenCode en la raíz del proyecto y ejecuta `/AbrirSesion` para comprobar el contexto. Después escribe: `Read @Vault/Tasks/01_MATCH_FOUNDATION_PLAN.md and execute only this task.` Si @ no resuelve, usa la ruta literal.
6. Comparte `Vault/Tasks/01_MATCH_FOUNDATION_PLAN_RESULT.md` para aprobar las decisiones. Al cerrar, usa `/CerrarSesion`.

El primer trabajo es diseño acotado, no implementación. Las guías académicas se resumen en Vault/08; conserva las originales para evidencias y pasos específicos. No hay proyecto final ni rúbrica independiente aún. No se incluyen credenciales.
