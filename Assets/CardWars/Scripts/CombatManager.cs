
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CombatManager : MonoBehaviour, ICombatAttackHandler
{
    [Header("COMBAT")]
    [SerializeField] private float moveSpeed = 20f;
    [SerializeField] private AnimationCurve movementCurve =
    AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private float maxAttackWait = 3f;
    [SerializeField] private float delayCombatNormalEnd = 0.15f;
    [Header("ATTACK TIMING")]
    [SerializeField]
    private float firstSlotAttackDelay = 0.5f;
    [SerializeField]
    private float nextLaneDelay = 0.5f;
    [SerializeField]
    private float phaseDelay = 0.5f;
    private Coroutine combatRoutine;
    private CombatMovement combatMovement;

    private AttackBuilder attackBuilder;
    private CombatDamageResolver combatDamageResolver;
    private AttackExecutor attackExecutor;
    private CombatAbilityResolver combatAbilityResolver;


    private void Awake()
    {
        combatMovement = new CombatMovement(
            moveSpeed,
            movementCurve
        );

        attackBuilder = new AttackBuilder();

        combatDamageResolver = new CombatDamageResolver();

        attackExecutor = new AttackExecutor(
            combatMovement,
            combatDamageResolver,
            maxAttackWait
        );

        combatAbilityResolver = new CombatAbilityResolver(
            maxAttackWait
        );
    }

    private void OnEnable()
    {
        PhasesSystem.OnFaseCombateIniciada += StartCombat;
        RegisterWithResolver();
    }

    private void OnDisable()
    {
        PhasesSystem.OnFaseCombateIniciada -= StartCombat;

        BattleResolver resolver = GameManager.Instance?.Resolver;

        if (resolver != null)
            resolver.UnregisterAttackHandler(this);
    }

    private void StartCombat()
    {
        if (combatRoutine != null)
            return;

        combatRoutine = StartCoroutine(ResolveCombat());
        RegisterWithResolver();

    }

    private void RegisterWithResolver()
    {
        BattleResolver resolver = GameManager.Instance?.Resolver;

        if (resolver != null)
            resolver.RegisterAttackHandler(this);
    }

    // =====================================================
    // COMBAT
    // =====================================================


    private IEnumerator ResolveCombat()
    {
        BoardManager board = BoardManager.Instance;

        if (board == null)
        {
            Debug.LogError("COMBAT - BoardManager not found.");
            combatRoutine = null;
            yield break;
        }

        LandLane[] lanes = board.GetOrderedLanes().ToArray();

        bool allyFirst = GameManager.Instance.AllyHasPriority;

        for (int i = 0; i < lanes.Length; i++)
        {
            LandLane lane = lanes[i];

            if (lane == null)
                continue;

            Debug.Log($"COMBAT - Lane {lane.LaneID}");

            yield return ResolveLane(lane, allyFirst);

            // Esperar antes de pasar al siguiente carril.
            if (i < lanes.Length - 1 && nextLaneDelay > 0f)
            {
                yield return new WaitForSeconds(nextLaneDelay);
            }
        }

        combatRoutine = null;

        PhasesSystem.Instance.CompleteCombat();
    }
    private IEnumerator ResolveLane(
    LandLane lane,
    bool allyFirst)
    {   

        // Si el carril está vacío, omitir todas sus fases.
        if (IsLaneEmpty(lane))
        {
            Debug.Log($"COMBAT - Lane {lane.LaneID} empty, skipping phases.");
            yield break;
        }

        List<AttackOrder> attacks = new();

        attackBuilder.AddSideAttacks(lane, allyFirst, attacks);
        attackBuilder.AddSideAttacks(lane, !allyFirst, attacks);

        // ==============================
        // EARLY
        // ==============================
        yield return ResolveEarlyPhase(attacks);

        RemoveAllDefeatedTroops();

        if (GameManager.Instance?.Resolver != null)
            yield return GameManager.Instance.Resolver.WaitUntilIdle();

        if (phaseDelay > 0f)
            yield return new WaitForSeconds(phaseDelay);

        // ==============================
        // NORMAL
        // ==============================
        BattleResolver resolver = GameManager.Instance?.Resolver;

        // Frenzy queda pendiente hasta terminar Normal.
        resolver?.BeginAttackWindow();

        // Posponer las muertes durante Normal.
        resolver?.SetNormalDeathHold(true);

        // Ejecutar todos los ataques normales.
        yield return ResolveNormalPhase(attacks, allyFirst);

        // Los ataques ya terminaron y regresaron.
        // Dar un pequeño margen visual.
        yield return new WaitForSeconds(delayCombatNormalEnd);

        // Ahora permitir las muertes.
        resolver?.SetNormalDeathHold(false);

        // Solicitar las muertes pendientes.
        RemoveAllDefeatedTroops();

        // Liberar los ataques Frenzy pendientes.
        resolver?.EndAttackWindow();

        // Esperar a que se resuelvan KO, muertes y Frenzy.
        if (resolver != null)
            yield return resolver.WaitUntilIdle();

        if (phaseDelay > 0f)
            yield return new WaitForSeconds(phaseDelay);

        // ==============================
        // LATE
        // ==============================
        yield return ResolveLatePhase(lane, allyFirst);

        RemoveAllDefeatedTroops();

        if (GameManager.Instance?.Resolver != null)
            yield return GameManager.Instance.Resolver.WaitUntilIdle();

        Debug.Log($"COMBAT - Lane {lane.LaneID} finished");
    }
    // =====================================================
    // EARLY PHASE
    // =====================================================

    private IEnumerator ResolveEarlyPhase(
     List<AttackOrder> attacks)
    {
        Debug.Log("COMBAT - EARLY");

        yield return combatAbilityResolver.ResolveOverstrike(
            attacks
        );

        // FUTURO:
        // - Dominios Early
        // - Pasivas Early
    }
    // =====================================================
    // NORMAL PHASE
    // =====================================================

    private IEnumerator ResolveNormalPhase(List<AttackOrder> attacks, bool allyFirst)
    {
        Debug.Log("COMBAT - NORMAL");

        // Conceder oportunidades a ambos bandos.
        foreach (AttackOrder attack in attacks)
        {
            TroopInGame troop = attack.Attacker;

            if (troop != null && troop.CanAttack)
                troop.GrantAttackOpportunity();
        }

        // Primero el equipo con prioridad.
        yield return ResolveSideAttacks(attacks, allyFirst);

        // Después el equipo contrario.
        yield return ResolveSideAttacks(attacks, !allyFirst);

        // Limpiar oportunidades restantes.
        foreach (AttackOrder attack in attacks)
        {
            if (attack.Attacker != null)
                attack.Attacker.RemoveAttackOpportunity();
        }
    }
    // =====================================================
    // LATE PHASE
    // =====================================================
    private IEnumerator ResolveLatePhase(
       LandLane lane,
       bool allyFirst)
    {
        Debug.Log($"COMBAT - LATE - Lane {lane.LaneID}");

        yield return combatAbilityResolver.ResolveDoubleAttack(
            lane,
            allyFirst
        );

        yield return combatAbilityResolver.ResolveDoubleAttack(
            lane,
            !allyFirst
        );

        // FUTURO:
        // - Dominios Late
        // - Otras habilidades Late
    }


    // =====================================================
    // SIDE ATTACK ORDER
    // =====================================================

    private IEnumerator ResolveSideAttacks(
        List<AttackOrder> attacks,
        bool isAlly)
    {
        AttackOrder secondSlotAttack = attacks.Find(
            a => a.Attacker.IsAlly == isAlly &&
                 a.Slot == 2
        );

        AttackOrder firstSlotAttack = attacks.Find(
            a => a.Attacker.IsAlly == isAlly &&
                 a.Slot == 1
        );

        Coroutine secondRoutine = null;
        Coroutine firstRoutine = null;

        // SecondSlot ataca primero.
        if (secondSlotAttack != null)
        {
            secondRoutine = StartCoroutine(ExecuteNormalOpportunity(secondSlotAttack));
        }

        // FirstSlot empieza 0.5 segundos después.
        if (firstSlotAttack != null)
        {
            if (secondRoutine != null)
            {
                yield return new WaitForSeconds(
                    firstSlotAttackDelay
                );
            }

            firstRoutine = StartCoroutine(ExecuteNormalOpportunity(firstSlotAttack));
        }

        // Esperar los ataques y regresos de este bando.
        if (secondRoutine != null)
            yield return secondRoutine;

        if (firstRoutine != null)
            yield return firstRoutine;
    }
    private IEnumerator ExecuteNormalOpportunity(AttackOrder attack)
    {
        if (attack == null || attack.Attacker == null)
            yield break;

        TroopInGame troop = attack.Attacker;

        // No puede ejecutar un ataque Normal sin oportunidad.
        if (!troop.HasAttackOpportunity)
            yield break;

        yield return attackExecutor.ExecuteAttack(attack);

        // Se consume incluso si perdió el ataque por Stun.
        troop.RemoveAttackOpportunity();
    }
   

  
   
    // =====================================================
    // DEATH CHECK
    // =====================================================
    private void RemoveAllDefeatedTroops()
    {
        BattleResolver resolver = GameManager.Instance?.Resolver;

        if (resolver == null)
            return;

        resolver.ScanBoard((troop, lane) =>
        {
            if (troop != null &&
                troop.CurrentHealth <= 0 &&
                !troop.HasAttackOpportunity)
            {
                resolver.RequestDeath(troop);
            }
        });
    }
  

    // =====================================================
    // EXTRA ATTACK
    // =====================================================


    private IEnumerator ExecuteExtraAttack(
        TroopInGame attacker,
        LandLane lane)
    {
        if (attacker == null ||
            lane == null ||
            !attacker.CanAttack)
        {
            yield break;
        }

        GameObject root = attacker.transform.parent != null
            ? attacker.transform.parent.gameObject
            : attacker.gameObject;

        TroopDisplay display =
            root.GetComponentInChildren<TroopDisplay>();

        if (display == null ||
            display.TroopAnimator == null)
        {
            yield break;
        }

        AttackOrder extraAttack = attackBuilder.BuildAttack(
            attacker,
            lane,
            root,
            display
        );

        if (extraAttack == null)
            yield break;

        // Conservar la validación original:
        // un ataque extra requiere un objetivo válido.
        if (extraAttack.Target == null &&
            extraAttack.PortalTarget == null)
        {
            yield break;
        }

        yield return attackExecutor.ExecuteAttack(extraAttack, true);
    }


    // =====================================================
    // CHECK EMPTY LANE
    // =====================================================

    private bool IsLaneEmpty(LandLane lane)
    {
        if (lane == null)
            return true;

        for (int slot = 1; slot <= 2; slot++)
        {
            if (lane.GetTroop(true, slot) != null ||
                lane.GetTroop(false, slot) != null)
            {
                return false;
            }
        }

        return true;
    }

    public IEnumerator ExecuteQueuedAttack(TroopInGame troop)
    {
        if (troop == null || !troop.CanAttack)
            yield break;

        LandLane troopLane = null;

        GameManager.Instance?.Resolver?.ScanBoard(
            (foundTroop, lane) =>
            {
                if (foundTroop == troop)
                    troopLane = lane;
            }
        );

        if (troopLane == null)
            yield break;

        yield return ExecuteExtraAttack(troop, troopLane);
    }
}
