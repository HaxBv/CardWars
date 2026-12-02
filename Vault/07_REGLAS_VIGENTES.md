# Reglas de diseño vigentes y asuntos pendientes

## Confirmado por el diseñador
- Card Wars: ocho carriles (1–2 Heights, 3–6 Land, 7–8 Water), restricciones por terreno. Dos bandos. Fases de preparación de tropas, luego hechizos/dominios, y combate automático. Prioridad inicial aleatoria, alterna por ronda; Alba/Ocaso comparten prioridad. Los jugadores deciden durante preparación y selección, no controlan cada ataque.
- Cartas sin niveles ni XP individual. La cuenta puede progresar sin aumentar estadísticas base de cartas.
- Modo principal: PvP online síncrono por turnos, inspirado en Plants vs. Zombies Heroes. Dos humanos conectados toman sus propias decisiones de preparación y el combate se resuelve automáticamente. Se requieren matchmaking público y sesiones privadas con código compartible; se conservan las pruebas locales. El enfoque histórico de mazo defensivo offline y defensor automático queda superado para la hoja de ruta principal; Lab 09 sigue separado.
- Early Domains → Overstrike → intercambio normal de ambos bandos → DoubleAttack → Late Domains. Orden de carriles 1 a 8, prioridad primero; confirmar semántica exacta de slots contra código y diseñador (comentarios históricos contradictorios). Team permite compartir espacio; no compactar automáticamente al morir una tropa.
- Mientras la partida siga activa, daño normal a 0 HP no cancela una oportunidad de ataque ya concedida; Destroy/Execute sí. Execute suprime OnDeath propio cuando se implemente, no necesariamente observadores globales. OnDamaged solo por daño efectivo a HP, no escudo/armadura.
- Durante intercambio normal, acumular eventos OnDamaged y despacharlos tras terminar ambos bandos y volver a sus posiciones, antes de DoubleAttack, solo si la partida sigue activa. No agrupar impactos distintos. Validar propietario/objetivo al resolver. Aún no implementado según auditoría. Definir interacción exacta con muertes y ataques extra antes de programar.
- Overstrike no desplaza y usa Attack si no tiene clip específico. DoubleAttack usa Attack de respaldo. DestroyNear para mismo carril (desplazamiento visual como ataque normal), DestroyFar para otro carril (sin desplazamiento); ambos usan Attack como respaldo. SpecialAbility se omite si no existe. Aplicar efectos al evento de impacto correspondiente en modo visual existente; no convertir una animación ofensiva en un ataque mecánico. No usar eventos de Animator como autoridad del servidor. AbilityImpact/AbilityEnd no están conectados según auditoría.
- Poison: 1 daño puro por tick, acumulación hasta 10; Burn: marca que añade daño al siguiente impacto; BleedingAttack: próximo movimiento recibe daño según distancia; Frost acumulable hasta 3. Frenzy por KO, no por romper escudo. Hunter/Charm cambian ocupación; desplazamiento visual no activa movimiento real. AntiSpell/AntiAbility inmunidad prevista, no implementada. Silence y Anchor son futuras ideas, no tareas actuales.

### Victoria de partida
- El primer jugador que destruye el portal rival gana de inmediato. La primera destrucción en el orden de resolución determinista fija el ganador; la prioridad de juego forma parte de ese orden. Ni los frames ni los callbacks de animación deciden el resultado. La destrucción de portal nunca produce empate.
- Al alcanzar el estado terminal se cancelan todas las acciones, ataques y reacciones aún sin resolver, incluidos ataques ya concedidos y eventos OnDamaged pendientes. No se abre otro carril, fase, período ni ronda. No se termina la ventana de combate para permitir una segunda destrucción.
- **Superado:** el cierre al final de la ventana y el empate por doble pérdida propuestos en el plan inicial. Esta regla no decide qué ocurre por tiempo límite u otras causas ajenas a la destrucción de portal.

### Break
- Un ataque válido con Break destruye por completo el Shield restante, sin importar la cantidad de daño del ataque. Ignora Armor y ShieldArmor.
- El excedente pasa directamente a Health: `healthDamage = max(0, damage - shieldBeforeImpact)`, donde `shieldBeforeImpact` es el Shield restante inmediatamente antes del impacto. Sin Shield, se aplica directamente todo el daño a Health.
- Romper Shield por sí solo no dispara OnDamaged; debe haber pérdida efectiva de Health.
- **Superado:** el criterio histórico de que el excedente de Break no atraviesa Shield. El cambio se limita a Break; no redefine el daño normal.

### Preservación de pasivas
- Conservar todas las pasivas existentes y sus interacciones. No reinterpretarlas, simplificarlas ni rediseñarlas sin aprobación explícita.
- Antes de migrar reglas de combate, documentar y validar cada pasiva individualmente: activación, orden, objetivos, efecto, límites e interacciones aplicables. Distinguir el comportamiento validado de las brechas de implementación y de las propuestas no aprobadas.

## Conciliación antes de cambiar reglas
- Auditoría apunta a slot 2 como objetivo frontal y excepción second-only; confirmar paridad de Team/slots con pruebas antes de extracción.
- Stun/Frost: el rediseño histórico (Stun básico dura la ronda; Frost consume solo ataque normal; ambos bloquean Overstrike sin consumir) no es una regla vigente ni un supuesto de migración. Preservar y validar sus interacciones existentes, incluidos extras; cualquier rediseño requiere aprobación explícita.
- OnDamaged SmilingShade: enemigo vivo con HP <=3 tras daño. Confirmar si condición debe evaluarse al impacto o al procesar lote, y si cruza umbral o cualquier daño que deja <=3.
- Resolver antes de autorizar implementación: mana inicial/ingreso/tope/arrastre, límite de acciones y peso, composición de mazos, robo, agotamiento, duración límite y su resultado, recompensas al defensor y política de hechizos/dominios incompletos. No tomar valores de guías de héroes como reglas de Card Wars.
