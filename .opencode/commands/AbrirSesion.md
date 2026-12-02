# /AbrirSesion — recuperar contexto vigente

Read-only recovery. Do not modify files, run cloud writes, install packages, start Play Mode or implement anything.

1. Read AGENTS.md, Vault/06_ESTADO_Y_CONTINUIDAD.md, Vault/10_ACTIVE_CHECKPOINT.md (if present), and the relevant part of Vault/09_ROADMAP_PVP.md. Identify the active task, not just the last numbered task.
2. Read that task's specification and latest result; consult only relevant GameDesign index/sections and Vault/07_REGLAS_VIGENTES.md or 08_REQUISITOS_ACADEMICOS.md when needed. Read the latest bitacora only if newer or necessary. Historical Vault 00–05 and Phase 00 audit are not live instructions.
3. Reconcile the checkpoint with read-only Git status, diff summaries and relevant source/assets. Inspect only what matters. Report stale/missing checkpoints, untracked files and discrepancies; do not assume authorship. Check MCP/editor availability without changing state; mark unavailable checks as unknown. Do not assume cloud publication or tests from local files.
4. Distinguish implementation, local tests, live/manual evidence, blockers and deferred work. Carry forward unresolved items from earlier tasks. If a task was interrupted, identify the last verified step and exact next operation; avoid repeating already completed work or uncertain external writes.
5. Report in Spanish: active task and status; last checkpoint and verified results; unfinished steps and acceptance checks; blockers/deferred items; relevant design decisions; environment/MCP/Git status; exact recommended next action or prompt. If evidence is missing, say so. Keep context compact.

Stop and wait for explicit implementation instructions. Never automatically advance the roadmap.
