
using System;
using System.Collections;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

public class BattleResolver : MonoBehaviour
{
    public static BattleResolver Instance { get; private set; }

    private readonly Queue<IEnumerator> pendingActions = new();
    private readonly List<TroopInGame> deferredAttackRequests = new();
    private readonly Queue<IEnumerator> pendingReactions = new();
    private readonly Queue<IEnumerator> pendingDeathFinishes = new();

    private readonly HashSet<TroopInGame> pendingDeaths = new();
    private ICombatAttackHandler attackHandler;
    private readonly MovementAbilityResolver movementAbilityResolver = new();
    private readonly StatusEffectResolver statusEffectResolver = new();

    private readonly AbilityRegistry abilityRegistry = new();

    public AbilityRegistry AbilityRegistry => abilityRegistry;

    private TriggerDispatcher triggerDispatcher;
    private readonly FilterResolver filterResolver = new();
    private readonly ConditionResolver conditionResolver = new();
    private readonly AbilityExecutor abilityExecutor = new();

    private bool isResolving;
    private int batchDepth;
    private int attackWindowDepth;
    private bool holdNormalDeaths;

    public bool IsResolving => isResolving;

    [SerializeField]
    private float idleWarningSeconds = 5f;

    [Header("ABILITY REGISTRY TEST")]

    [SerializeField]
    private TriggerType testTrigger = TriggerType.OnDeploy;

    [ShowInInspector, ReadOnly]
    private int RegisteredAbilityOwners =>
        abilityRegistry.RegisteredTroopCount;

    public int PendingActions =>
        pendingActions.Count +
        pendingReactions.Count +
        pendingDeathFinishes.Count;

    private bool HasPendingWork =>
        pendingActions.Count > 0 ||
        pendingReactions.Count > 0 ||
        pendingDeathFinishes.Count > 0;
    public bool IsQueueBusy =>
    isResolving ||
    HasPendingWork ||
    batchDepth > 0 ||
    attackWindowDepth > 0;

    public static event Action<bool> OnQueueBusyChanged;

    private bool lastQueueBusy;
    public bool HasPendingReactions =>
    pendingReactions.Count > 0 ||
    pendingDeathFinishes.Count > 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        triggerDispatcher = new TriggerDispatcher(
            abilityRegistry
        );
    }
    public void DispatchTrigger(TriggerContext context)
    {
        if (context == null)
            return;

        var abilities =
            triggerDispatcher.CollectAbilities(context);

        if (abilities.Count == 0)
            return;

        // Ordenar únicamente los candidatos encontrados.
        abilities.Sort(CompareAbilityOrder);

        BeginBatch();

        try
        {
            foreach (AbilityContext abilityContext in abilities)
            {
                EnqueueReaction(
                    ResolveAbility(abilityContext)
                );
            }
        }
        finally
        {
            EndBatch();
        }
    }
    private IEnumerator ResolveAbility(
    AbilityContext context)
    {
        if (context == null ||
            !context.IsOwnerInstanceValid)
        {
            yield break;
        }

        if (!abilityRegistry.IsRegistered(context.Owner))
            yield break;

        if (!context.OwnerInstance.HasAbility(context.Ability))
            yield break;

        if (!filterResolver.Evaluate(context))
            yield break;

        if (!conditionResolver.Evaluate(context))
            yield break;

        yield return abilityExecutor.Execute(context);
    }
    private int CompareAbilityOrder(
    AbilityContext a,
    AbilityContext b)
    {
        int orderA = GetAbilityOrder(a.Owner);
        int orderB = GetAbilityOrder(b.Owner);

        int result = orderA.CompareTo(orderB);

        if (result != 0)
            return result;

        return GetAbilityIndex(a).CompareTo(
            GetAbilityIndex(b));
    }

    private int GetAbilityIndex(AbilityContext context)
    {
        var abilities = context.OwnerInstance.CurrentAbilities;

        for (int i = 0; i < abilities.Count; i++)
        {
            if (ReferenceEquals(abilities[i], context.Ability))
                return i;
        }

        return int.MaxValue;
    }
    private int GetAbilityOrder(TroopInGame troop)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null || troop == null)
            return int.MaxValue;

        if (!board.TryGetTroopLocation(
            troop,
            out GameObject root,
            out int laneID,
            out bool isAlly))
        {
            return int.MaxValue;
        }

        LandLane lane = board.GetLane(laneID);

        if (lane == null)
            return int.MaxValue;

        // Identificar el slot ocupado.
        int slot;

        if (lane.GetTroop(isAlly, 2) == root)
            slot = 2;
        else if (lane.GetTroop(isAlly, 1) == root)
            slot = 1;
        else
            return int.MaxValue;

        bool allyFirst =
            GameManager.Instance.AllyHasPriority;

        int sideOrder =
            isAlly == allyFirst ? 0 : 1;

        int slotOrder = slot == 2 ? 0 : 1;

        return ((laneID - 1) * 4) +
               (sideOrder * 2) +
               slotOrder;
    }
    private void HandleRoundStarted()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.StartRound));
    }

    private void HandleRoundEnded()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.EndRound));
    }

    private void HandlePeriodStarted()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.StartPeriod));
    }

    private void HandlePeriodEnded()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.EndPeriod));
    }

    private void HandleDayStarted()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.StartDay));
    }

    private void HandleDayEnded()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.EndDay));
    }

    private void HandleNightStarted()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.StartNight));
    }

    private void HandleNightEnded()
    {
        DispatchTrigger(new TriggerContext(
            TriggerType.EndNight));
    }
    private void OnEnable()
    {
        if (Instance != this)
            return;

        BoardManager.OnTroopMoved += HandleTroopMoved;

        // ROUND
        PhasesSystem.OnRoundStarted += HandleRoundStarted;
        PhasesSystem.OnRoundEnded += HandleRoundEnded;

        // PERIOD
        PhasesSystem.OnTimeOfDayStarted += HandlePeriodStarted;
        PhasesSystem.OnTimeOfDayEnded += HandlePeriodEnded;

        // DAY - ALBA
        PhasesSystem.OnAlbaStarted += HandleDayStarted;
        PhasesSystem.OnAlbaEnded += HandleDayEnded;

        // NIGHT - OCASO
        PhasesSystem.OnOcasoStarted += HandleNightStarted;
        PhasesSystem.OnOcasoEnded += HandleNightEnded;
    }

    private void OnDisable()
    {
        BoardManager.OnTroopMoved -= HandleTroopMoved;

        // ROUND
        PhasesSystem.OnRoundStarted -= HandleRoundStarted;
        PhasesSystem.OnRoundEnded -= HandleRoundEnded;

        // PERIOD
        PhasesSystem.OnTimeOfDayStarted -= HandlePeriodStarted;
        PhasesSystem.OnTimeOfDayEnded -= HandlePeriodEnded;

        // DAY - ALBA
        PhasesSystem.OnAlbaStarted -= HandleDayStarted;
        PhasesSystem.OnAlbaEnded -= HandleDayEnded;

        // NIGHT - OCASO
        PhasesSystem.OnOcasoStarted -= HandleNightStarted;
        PhasesSystem.OnOcasoEnded -= HandleNightEnded;
    }
    private void HandleTroopMoved(
     GameObject troopRoot,
     int originLaneID,
     int destinationLaneID)
    {
        if (troopRoot == null)
            return;

        if (originLaneID == destinationLaneID)
            return;

        TroopInGame troop =
            troopRoot.GetComponentInChildren<TroopInGame>();

        if (troop == null || !troop.IsAlive)
            return;

        Debug.Log(
            $"EVENT - TroopMoved: {troop.CardData.CardName} | " +
            $"Lane {originLaneID} -> {destinationLaneID}"
        );

        if (troop.IsBleeding)
        {
            int damage = Mathf.Abs(
                destinationLaneID - originLaneID
            );

            troop.ConsumeBleeding();

            EnqueueReaction(
                movementAbilityResolver.ResolveBleeding(
                    troop,
                    damage
                )
            );
        }
    }
    public void NotifyTroopAppearance(TroopInGame troop)
    {
        if (troop == null || !troop.IsAlive)
            return;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return;

        if (!board.TryGetTroopLocation(
            troop,
            out _,
            out int laneID,
            out _))
        {
            return;
        }

        DispatchTrigger(
            new TriggerContext(
                TriggerType.OnDeploy,
                eventTroop: troop,
                destinationLaneID: laneID
            )
        );
    }

    private void HandleTroopEnteredPlay(
    TroopInGame enteredTroop,
    int destinationLaneID)
    {
        if (enteredTroop == null || !enteredTroop.IsAlive)
            return;

        Debug.Log(
            $"EVENT - TroopEnteredPlay: {enteredTroop.CardData.CardName} " +
            $"| Lane {destinationLaneID}"
        );

        BeginBatch();

        ScanBoard((troop, lane) =>
        {
            if (troop == null || !troop.IsAlive)
                return;

            // Solo reaccionan tropas del bando contrario.
            if (troop.IsAlly == enteredTroop.IsAlly)
                return;

            // No necesitan reaccionar si ya están
            // en el carril del despliegue.
            if (lane.LaneID == destinationLaneID)
                return;

            if (troop.HasPassive(AbilityPassive.Hunter))
            {
                EnqueueReaction(
                    movementAbilityResolver.ResolveHunter(
                        troop, enteredTroop)
                );
            }

            if (troop.HasPassive(AbilityPassive.Charm))
            {
                EnqueueReaction(
                    movementAbilityResolver.ResolveCharm(
                        troop, enteredTroop)
                );
            }
        });

        EndBatch();
    }
    // ==========================================
    // ATTACK HANDLER REGISTRATION
    // ==========================================

    public void RegisterAttackHandler(ICombatAttackHandler handler)
    {
        if (handler == null)
            return;

        attackHandler = handler;

        Debug.Log("BattleResolver: AttackHandler registrado.");
    }

    public void UnregisterAttackHandler(ICombatAttackHandler handler)
    {
        if (!ReferenceEquals(attackHandler, handler))
            return;

        attackHandler = null;

        Debug.Log("BattleResolver: AttackHandler desregistrado.");
    }
    public void SetNormalDeathHold(bool hold)
    {
        holdNormalDeaths = hold;
    }

    // Acciones normales: Attack, Frenzy, DoubleAttack.
    public void Enqueue(IEnumerator action)
    {
        if (action == null)
            return;

        pendingActions.Enqueue(action);
        TryStartQueue();
    }

    // Reacciones que deben resolverse antes
    // del siguiente ataque pendiente.
    public void EnqueueReaction(IEnumerator reaction)
    {
        if (reaction == null)
            return;

        pendingReactions.Enqueue(reaction);
        TryStartQueue();
    }

    private void TryStartQueue()
    {
        RefreshQueueBusyState();

        if (isResolving ||
            batchDepth > 0 ||
            !HasPendingWork)
        {
            return;
        }

        StartCoroutine(ResolveQueue());
    }

    public void BeginBatch()
    {
        batchDepth++;

        RefreshQueueBusyState();
    }
    public void EndBatch()
    {
        if (batchDepth <= 0)
            return;

        batchDepth--;

        TryStartQueue();
    }

    // Protege la resolución de ataques Normal.
    // Las reacciones siguen procesándose,
    // pero los ataques extra deben esperar.
    public void BeginAttackWindow()
    {
        attackWindowDepth++;

        RefreshQueueBusyState();
    }

    public void EndAttackWindow()
    {
        if (attackWindowDepth <= 0)
            return;

        attackWindowDepth--;

        if (attackWindowDepth > 0)
            return;

        // Registrar los ataques pendientes siguiendo
        // el orden de prioridad del tablero.
        if (deferredAttackRequests.Count > 0)
        {
            BeginBatch();

            ScanBoard((troop, lane) =>
            {
                for (int i = deferredAttackRequests.Count - 1;
                     i >= 0;
                     i--)
                {
                    if (deferredAttackRequests[i] != troop)
                        continue;

                    Enqueue(ResolveRequestedAttack(troop));

                    deferredAttackRequests.RemoveAt(i);
                }
            });

            // Descartar solicitudes de tropas que
            // ya no están presentes en el tablero.
            deferredAttackRequests.Clear();

            EndBatch();
        }

        TryStartQueue();
    }

    [Button("Probar eventos simultáneos")]
    private void TestBatch()
    {
        BeginBatch();

        Enqueue(TestAction("KO A"));
        Enqueue(TestAction("KO B"));
        Enqueue(TestAction("KO C"));

        EndBatch();
    }

    // Ejecutar las acciones en el orden registrado.
    private IEnumerator ResolveQueue()
    {
        isResolving = true;

        RefreshQueueBusyState();


        // Evitar ejecutar reacciones dentro
        // del mismo callback que las generó.
        yield return null;

        while (HasPendingWork)
        {
            // 1. Resolver primero todas las reacciones.
            if (pendingReactions.Count > 0)
            {
                IEnumerator reaction =
                    pendingReactions.Dequeue();

                yield return StartCoroutine(reaction);
                continue;
            }

            // 2. Finalizar muertes cuando ya no
            // quedan reacciones pendientes.
            if (pendingDeathFinishes.Count > 0)
            {
                IEnumerator finish =
                    pendingDeathFinishes.Dequeue();

                yield return StartCoroutine(finish);
                continue;
            }

            // 3. Durante Normal no iniciar
            // ataques adicionales pendientes.
            if (attackWindowDepth > 0)
            {
                yield return null;
                continue;
            }

            // 4. Ejecutar el siguiente ataque.
            IEnumerator action =
                pendingActions.Dequeue();

            yield return StartCoroutine(action);
        }

        isResolving = false;

        RefreshQueueBusyState();
    }
    public IEnumerator WaitUntilIdle()
    {
        float elapsed = 0f;
        bool warningShown = false;

        while (isResolving ||
               HasPendingWork ||
               batchDepth > 0 ||
               attackWindowDepth > 0)
        {
            elapsed += Time.unscaledDeltaTime;

            if (!warningShown &&
                idleWarningSeconds > 0f &&
                elapsed >= idleWarningSeconds)
            {
                warningShown = true;

                Debug.LogWarning(
                    "BattleResolver: WaitUntilIdle lleva " +
                    $"{elapsed:F1} segundos esperando. " +
                    $"IsResolving={isResolving}, " +
                    $"PendingActions={pendingActions.Count}, " +
                    $"PendingReactions={pendingReactions.Count}, " +
                    $"PendingDeaths={pendingDeathFinishes.Count}, " +
                    $"BatchDepth={batchDepth}, " +
                    $"AttackWindowDepth={attackWindowDepth}"
                );
            }

            yield return null;
        }
    }
 
    public void RequestDeath(TroopInGame troop)
    {
        if (troop == null ||
            troop.CurrentHealth > 0 ||
            troop.HasAttackOpportunity)
        {
            return;
        }
        // Durante Normal, las muertes esperan
        // hasta que termine el último ataque y su delay.
        if (holdNormalDeaths)
            return;

        // Evitar registrar dos veces la misma muerte.
        if (!pendingDeaths.Add(troop))
            return;

        EnqueueReaction(ResolveDeath(troop));
    }

    private IEnumerator ResolveDeath(TroopInGame troop)
    {
        // Esperar a que termine la llamada actual de daño.
        yield return null;

        if (troop == null ||
            troop.CurrentHealth > 0 ||
            troop.HasAttackOpportunity)
        {
            pendingDeaths.Remove(troop);
            yield break;
        }

        LandLane troopLane = null;

        ScanBoard((currentTroop, lane) =>
        {
            if (currentTroop == troop)
                troopLane = lane;
        });

        if (troopLane == null || !troop.ConfirmDeath())
        {
            pendingDeaths.Remove(troop);
            yield break;
        }

        Debug.Log(
            $"DEATH - {troop.CardData.CardName} confirmó su muerte."
        );

        // La eliminación se coloca al final de la Queue.
        // Las reacciones registradas por OnDeath y OnKill
        // tendrán oportunidad de ejecutarse antes.

        // La tropa permanece en el tablero mientras
        // se procesan sus reacciones OnDeath y OnKill.
        pendingDeathFinishes.Enqueue(
            FinishDeath(troop, troopLane)
        );
    }

    private IEnumerator FinishDeath(TroopInGame troop, LandLane lane)
    {
        if (troop != null &&
            lane != null &&
            troop.CurrentHealth <= 0)
        {
            lane.RemoveDefeatedTroop(troop);
        }

        pendingDeaths.Remove(troop);

        yield break;
    }

    // Recorrer el tablero en orden.
    public void ScanBoard(
     Action<TroopInGame, LandLane> inspect)
    {
        if (inspect == null)
            return;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return;

        bool allyFirst = GameManager.Instance != null
            ? GameManager.Instance.AllyHasPriority
            : true;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            InspectSide(lane, allyFirst, inspect);
            InspectSide(lane, !allyFirst, inspect);
        }
    }
    private void InspectSide(
        LandLane lane,
        bool isAlly,
        Action<TroopInGame, LandLane> inspect)
    {
        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject root = lane.GetTroop(isAlly, slot);

            if (root == null)
                continue;

            TroopInGame troop =
                root.GetComponentInChildren<TroopInGame>();

            if (troop != null)
                inspect(troop, lane);
        }
    }

    // Prueba temporal desde Odin Inspector.
    [Button("Probar Queue")]
    private void TestQueue()
    {
        Enqueue(TestAction("Acción A"));
        Enqueue(TestAction("Acción B"));
        Enqueue(TestAction("Acción C"));
    }

    private IEnumerator TestAction(string name)
    {
        Debug.Log("INICIO - " + name);

        yield return new WaitForSeconds(1f);

        Debug.Log("FIN - " + name);
    }

    [Button("Probar recorrido del tablero")]
    private void TestBoardScan()
    {
        ScanBoard((troop, lane) =>
        {
            Debug.Log(
                $"SCAN - Carril {lane.LaneID} | " +
                $"{troop.CardData.CardName} | " +
                $"Bando: {(troop.IsAlly ? "Aliado" : "Enemigo")}"
            );
        });
    }
    public void RegisterTroop(TroopInGame troop)
    {
        if (troop == null)
            return;

        abilityRegistry.RegisterTroop(troop);

        troop.OnDeploy -= HandleDeploy;
        troop.OnDeploy += HandleDeploy;

        troop.OnDamaged -= HandleDamaged;
        troop.OnDamaged += HandleDamaged;

        troop.OnDeath -= HandleDeath;
        troop.OnDeath += HandleDeath;

        troop.OnKill -= HandleKill;
        troop.OnKill += HandleKill;

        Debug.Log($"REGISTER - {troop.CardData.CardName}");
    }
    public void UnregisterTroop(TroopInGame troop)
    {
        if (troop == null)
            return;

        abilityRegistry.UnregisterTroop(troop);

        troop.OnDeploy -= HandleDeploy;
        troop.OnDamaged -= HandleDamaged;
        troop.OnDeath -= HandleDeath;
        troop.OnKill -= HandleKill;
    }

    [Button("Check Registered Abilities")]
    private void TestRegisteredAbilities()
    {
        Debug.Log(
            $"ABILITY REGISTRY - Trigger: {testTrigger}"
        );

        ScanBoard((troop, lane) =>
        {
            if (!abilityRegistry.IsRegistered(troop))
            {
                Debug.LogWarning(
                    $"NOT REGISTERED - {troop.CardData.CardName}"
                );

                return;
            }

            var abilities = abilityRegistry.GetAbilities(
                troop, testTrigger);

            Debug.Log(
                $"ABILITY CHECK - {troop.CardData.CardName} | " +
                $"Lane: {lane.LaneID} | " +
                $"Trigger: {testTrigger} | " +
                $"Matches: {abilities.Count}"
            );

            foreach (AbilityData ability in abilities)
            {
                Debug.Log(
                    $"ABILITY FOUND - {ability.Trigger} | " +
                    $"Filter: {ability.Filter} | " +
                    $"Condition: {ability.Condition} | " +
                    $"Effects: {ability.Effects?.Count ?? 0}"
                );
            }
        });
    }
    [Button("Check All Registered Abilities")]
    private void TestAllRegisteredAbilities()
    {
        ScanBoard((troop, lane) =>
        {
            if (!abilityRegistry.IsRegistered(troop))
            {
                Debug.LogWarning(
                    $"NOT REGISTERED - {troop.CardData.CardName}"
                );

                return;
            }

            var abilities = troop.CardInstance.CurrentAbilities;

            Debug.Log(
                $"ABILITY OWNER - {troop.CardData.CardName} | " +
                $"Lane: {lane.LaneID} | " +
                $"Total Abilities: {abilities.Count}"
            );

            foreach (AbilityData ability in abilities)
            {
                if (ability == null)
                    continue;

                Debug.Log(
                    $"{troop.CardData.CardName} | " +
                    $"Trigger: {ability.Trigger} | " +
                    $"Filter: {ability.Filter} | " +
                    $"Condition: {ability.Condition} | " +
                    $"Effects: {ability.Effects?.Count ?? 0}"
                );
            }
        });
    }
    private void HandleDeploy(TroopInGame deployedTroop)
    {
        if (deployedTroop == null)
            return;

        Debug.Log(
            $"EVENT - OnDeploy: {deployedTroop.CardData.CardName}"
        );

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return;

        if (!board.TryGetTroopLocation(
            deployedTroop,
            out _,
            out int laneID,
            out _))
        {
            return;
        }

        BeginBatch();

        try
        {
            NotifyTroopAppearance(deployedTroop);
            

            DispatchTrigger(
                new TriggerContext(
                    TriggerType.OnUnitSummoned,
                    eventTroop: deployedTroop,
                    destinationLaneID: laneID
                )
            );

            HandleTroopEnteredPlay(deployedTroop, laneID);

        }
        finally
        {
            EndBatch();
        }
    }
    private void HandleDamaged(TroopInGame target, int damage, TroopInGame attacker)
    {
        if (target == null)
            return;

        Debug.Log(
            $"EVENT - OnDamaged: {target.CardData.CardName} " +
            $"recibió {damage} de daño a su vida."
        );

        BeginBatch();

        ScanBoard((troop, lane) =>
        {
            Debug.Log(
                $"CHECK - {troop.CardData.CardName} " +
                $"observa el daño recibido por {target.CardData.CardName}"
            );
        });

        EndBatch();
    }
    private void HandleDeath(TroopInGame deadTroop)
    {
        if (deadTroop == null)
            return;

        Debug.Log(
            $"EVENT - OnDeath: {deadTroop.CardData.CardName} " +
            $"| Tipo: {deadTroop.DeathType}"
        );

        BeginBatch();

        ScanBoard((troop, lane) =>
        {
            // La tropa derrotada puede activar su propio KO,
            // excepto cuando fue ejecutada.
            if (troop == deadTroop)
            {
                if (deadTroop.DeathType == TroopDeathType.Execute)
                {
                    Debug.Log(
                        $"KO BLOCKED - {deadTroop.CardData.CardName}"
                    );
                }
                else
                {
                    Debug.Log(
                        $"KO ALLOWED - {deadTroop.CardData.CardName}"
                    );

                    // Aquí registraremos su habilidad KO.
                }

                return;
            }

            // Las demás tropas pueden reaccionar a OnDeath,
            // incluso cuando la víctima fue ejecutada.
            Debug.Log(
                $"CHECK - {troop.CardData.CardName} " +
                $"observa la muerte de {deadTroop.CardData.CardName} " +
                $"en carril {lane.LaneID}"
            );

            // Aquí registraremos las habilidades de observadores.
        });

        EndBatch();
    }
    private void HandleKill(
    TroopInGame attacker,
    TroopInGame victim)
    {
        if (attacker == null || victim == null)
            return;

        Debug.Log(
            $"EVENT - OnKill: {attacker.CardData.CardName} " +
            $"eliminó a {victim.CardData.CardName}"
        );

        BeginBatch();

        ScanBoard((troop, lane) =>
        {
            Debug.Log(
                $"CHECK - {troop.CardData.CardName} " +
                $"observa la eliminación de {victim.CardData.CardName}"
            );
        });

        EndBatch();
    }
    public void RequestAttack(TroopInGame troop)
    {
        if (troop == null)
            return;

        // Durante Normal, esperar a que ambos bandos
        // terminen sus ataques protegidos.
        if (attackWindowDepth > 0)
        {
            deferredAttackRequests.Add(troop);
            return;
        }

        Enqueue(ResolveRequestedAttack(troop));
    }

    private IEnumerator ResolveRequestedAttack(TroopInGame troop)
    {
        // Comprobar al ejecutar, no al encolar.
        if (troop == null || !troop.CanAttack)
            yield break;

        ICombatAttackHandler handler = attackHandler;

        if (handler == null)
        {
            Debug.LogWarning(
                "BattleResolver: No hay AttackHandler registrado."
            );

            yield break;
        }

        yield return handler.ExecuteQueuedAttack(troop);
    }
    [Button("Probar prioridad de reacciones")]
    private void TestReactionPriority()
    {
        BeginBatch();

        Enqueue(TestAttackWithReaction());
        Enqueue(TestAction("FRENZY PENDIENTE"));

        EndBatch();
    }

    private IEnumerator TestAttackWithReaction()
    {
        Debug.Log("ATAQUE INICIAL - Inicio");

        // Simular un KO detectado durante el ataque.
        EnqueueReaction(TestAction("KO SIMULADO"));

        yield return null;

        Debug.Log("ATAQUE INICIAL - Fin");
    }

    // ==========================================
    // END COMBAT STATUS EFFECTS
    // ==========================================

    public IEnumerator ResolveEndCombatEffects()
    {
        yield return WaitUntilIdle();

        BeginBatch();

        ScanBoard((troop, lane) =>
        {
            if (troop == null || !troop.IsAlive)
                return;

            EnqueueReaction(
                statusEffectResolver.ResolvePoison(troop)
            );
        });

        EndBatch();

        yield return WaitUntilIdle();
    }

    private void RefreshQueueBusyState()
    {
        bool currentState = IsQueueBusy;

        if (lastQueueBusy == currentState)
            return;

        lastQueueBusy = currentState;

        OnQueueBusyChanged?.Invoke(currentState);
    }
}

