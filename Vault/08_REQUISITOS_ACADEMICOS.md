# Laboratorios 09–13 — adaptación Card Wars

Fuente: guías GLAB-S09 a GLAB-S13 de Desarrollo de Videojuegos en Soluciones Cloud, 2026-02, contenidas en Laboratorios.zip. Este es un índice resumido de los procedimientos escritos, no reemplaza las guías ni sus capturas. Las guías parten de un proyecto de semanas 1–8 que Card Wars no tiene. Proyecto final y rúbrica independiente aún no entregados. La versión concreta de SDK/CLI deberá verificarse cuando corresponda. No fingir cumplimiento ni capturas.

El producto sigue la [hoja de ruta PvP síncrona](09_ROADMAP_PVP.md). Lab 09 asíncrono es una brecha académica separada: PvP en vivo, matchmaking o sesiones por código no demuestran por sí solos los requisitos siguientes.

## 09 — Rivales asíncronos (brecha académica)
- Authentication y Cloud Save: defensa pública congelada/versionada, nombre/nivel/trofeos y mazo/estrategia autorizados; inventario protegido y catálogo autoritativo. No publicar mano privada, saldo ni inventario completo. Leer otra cuenta, impedir escritura ajena.
- Índice público de nivel entero, Cloud Code búsqueda por franja ±2, incremento 2 hasta ±10, detener con 2 candidatos válidos (según guía). Excluir propio ID, medir consultas y lecturas incluyendo respuestas descartadas; manejar ausencia de rival y defensa vacía. Validar propiedad, copias y catálogo del mazo, no confiar en estadísticas declaradas. Combatir contra defensa real offline y rechazar autoataque y mazo no poseído.
- Evidencia: mínimo tres cuentas/perfiles, tabla de nivel/franja/candidatos/consultas/lecturas, captura pública y rechazo de escritura ajena, pruebas de límites, código/configuración de índice, guía resuelta y conclusiones. El ejemplo permite perfiles anónimos separados.

## 10 — Progresión autoritativa
- Remote Config con XP, niveles, botín y nodos. Ejemplo: 50 victoria, 15 derrota, +1 por turno hasta 20; costo de subir nivel n = 100*n², máximo 10. Valores a aprobar para Card Wars; definir unidad de turno. Subida múltiple, sobrante, tope. Cuenta gana XP; XP/nivel de héroe incompatible con cartas sin niveles y debe justificarse en informe (posible efecto en nota).
- Botín servidor por pesos/semilla independiente del combate; victoria solamente según ejemplo. Recompensas e idempotencia con ID de operación estable, write locks y escrituras protegidas coherentes, sin doble cobro/premio. Nodos opcionales adaptados a desbloqueos que no alteran estadísticas de cartas; demostrar rechazo por prerrequisitos y repetición.
- Evidencia: pruebas puras, configuración, antes/después del perfil protegido, reintento mismo ID sin premio doble, rechazo de manipulación, código y conclusiones.

## 11 — Leaderboards
- Tabla descendente keepLatest, reinicio mensual con archivo, rangos Oro/Plata/Bronce. Publicar total de trofeos desde Cloud Code tras persistir resultado; recuperación ante fallo de ranking sin duplicar premio. Victoria suma, derrota resta con suelo cero (cantidades por aprobar). Cliente solo lee: top 10, propio rango y 5 vecinos por lado, sin clasificar cuando corresponda.
- Access Control niega escritura al principal Player; prueba explícita de puntaje falso rechazado y escritura de servidor aceptada. Vista temporada: cierre desde servidor y premio previsto, sin exigir entrega al cierre.
- Evidencia: tabla/configuración/política, varias cuentas autenticadas, captura cliente y dashboard, rechazo de manipulación, conclusiones.

## 12 — LiveOps
- Remote Config + Game Overrides calendarizados UTC con inicio/fin, valor base apagado. Descuentos de tienda, catálogo y botín exclusivo de evento (requieren tienda mínima aprobada). Ejemplo daño x1.25 y descuento 30%; no alterar reglas a mitad de partida ni estadísticas base por nivel. Si se aprueba modificador temporal, fijarlo al iniciar partida y guardar versión para replay.
- Vista del evento consultada cada 15 s como en guía, contador basado en tiempo del servidor y tiempo monotónico local; comprobar aparición/desaparición sin reiniciar. Segmento nuevos calculado en servidor (ejemplo nivel <=1), recompensa una vez, probar dos cuentas.
- Evidencia: JSON/base y override, tabla cambio/base/evento/UTC/métrica, video activación automática, capturas y conclusiones.

## 13 — Analytics
- Consentimiento explícito antes de recolectar y enlace privacidad. Plan de nombres snake_case en español y constantes; crear parámetros/eventos y habilitarlos en Event Manager. Sin datos personales. Resultados y transacciones confirmados por servidor.
- Nueve eventos de ejemplo: juego_iniciado, tutorial_completado, primer_combate_iniciado, combate_iniciado, combate_ganado, combate_perdido, tienda_abierta, personaje_comprado, compra_fallida_sin_fondos. Adaptar personaje a carta/sobre de forma explícita, definir tutorial u onboarding real, no emitir ficticios. Parámetros: carta/heroe, origen, moneda, nivel_rival, turnos, segundos, precio, faltante según evento. Definir atribución de uso de cartas sin inflar conteos de partidas.
- Evidencia: sesiones reales con identidades distintas, consola y Valid Events, embudo de cuatro pasos (inicio, tutorial, primer combate, compra), gráfico victorias/derrotas por carta y nivel rival, interpretación de caídas y sesgos. Considerar latencia del dashboard. Entregar plan, capturas y conclusiones.

## Dependencias y entregas
Primero contrato de partida, identidad/persistencia protegida, inventario/mazos, resultado autoritativo, luego recompensas, ranking, eventos y analytics. Puede desarrollarse infraestructura UGS en paralelo a simulación una vez aprobada. Guías piden entregables ApellidoNombre_LabNN.zip (sin claves/bin/obj) y Canvas pide guía resuelta con conclusiones. Registrar evidencias reales desde el principio. No asumir que ejemplo de kit Tienda/ o S01–S08 está instalado. Toda diferencia de diseño debe declararse.
