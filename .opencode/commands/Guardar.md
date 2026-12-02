# /CerrarSesion — guardar contexto

Documentation-only checkpoint. Do not start or continue implementation, run cloud writes, change Unity assets, install packages, reset Git, commit or push.

1. Inspect read-only Git status and relevant diff summaries. Preserve user edits; mark uncertain authorship as unknown. Identify active task and its actual state, including partially finished work and operations that may have been interrupted.
2. Update Vault/10_ACTIVE_CHECKPOINT.md with a complete current recovery record following AGENTS.md. Preserve unresolved work from earlier tasks, exact remaining acceptance checks, test evidence and the next executable step. If the file is missing, create it; if stale, reconcile it first. Record timestamps with timezone offset.
3. Update Vault/06_ESTADO_Y_CONTINUIDAD.md with a concise milestone summary, active task, next action, blockers, deferred backlog and links to task results/checkpoint. Update roadmap status only if explicitly authorized; do not mark incomplete tasks completed. Update or create the active task result when needed to record actual partial progress, preserving prior evidence.
4. Append a dated, timestamped entry to Vault/Bitacoras/YYYY-MM-DD.md; preserve earlier entries. Record session changes, decisions, evidence, unresolved risks and next action. Update Vault/07_REGLAS_VIGENTES.md only for explicit approved design decisions and Vault/08_REQUISITOS_ACADEMICOS.md only for real new requirements/evidence. Reference GDD rather than duplicating it; report conflicting design instead of silently changing it.
5. Re-read saved checkpoint and continuity note to verify consistency. Never save credentials, tokens, full player IDs or session codes. Do not overwrite historical Vault 00–05 or the Phase 00 audit.

Report in Spanish: files saved; task state; exact tests passed/failed/not run; what remains and why; next action/prompt for a new session. Clearly say if saving failed. Do not claim a checkpoint was written if it was not.
