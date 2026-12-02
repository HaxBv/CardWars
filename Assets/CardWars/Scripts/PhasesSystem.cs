using Sirenix.OdinInspector;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PhasesSystem : MonoBehaviour
{

    public static PhasesSystem Instance;
    // ==========================================
    // EVENTS - COMPATIBILIDAD
    // ==========================================

    public static event Action OnFinDeTurno;
    public static event Action OnFaseCombateIniciada;
    public static event Action OnFinDelCombate;
    public static event Action<TurnPhase> OnPhaseChanged;


    // ==========================================
    // EVENTS - RONDA Y MOMENTO DEL DÍA
    // ==========================================

    public static event Action OnRoundStarted;
    public static event Action OnRoundEnded;

    public static event Action OnTimeOfDayStarted;
    public static event Action OnTimeOfDayEnded;

    public static event Action OnAlbaStarted;
    public static event Action OnAlbaEnded;

    public static event Action OnOcasoStarted;
    public static event Action OnOcasoEnded;



    // ==========================================
    // ROUND / TIME OF DAY
    // ==========================================

    [Header("Round")]
    [SerializeField, Min(1)] private int currentRound = 1;

    [SerializeField]
    private TimeOfDay currentTimeOfDay =
        TimeOfDay.Alba;

    [Header("Turn")]
    [SerializeField, Range(1, 5)]
    private int pasoTurnoActual = 1;

    [SerializeField] private TurnPhase currentPhase;
    [SerializeField] private PlayerTurn currentPlayerTurn;

    [Header("Priority")]
    [SerializeField] private PlayerTurn firstRoundPriority;
    [SerializeField] private PlayerTurn currentPriority;


    // ==========================================
    // PROPERTIES
    // ==========================================

    public int CurrentRound => currentRound;
    private bool combatInProgress;
    private bool isFinishingCombat;

    public bool IsCombatInProgress => combatInProgress;
    public TimeOfDay CurrentTimeOfDay => currentTimeOfDay;

    public TurnPhase CurrentPhase => currentPhase;

    public PlayerTurn CurrentPlayerTurn => currentPlayerTurn;

    public PlayerTurn CurrentPriority => currentPriority;

    public int CurrentStep => pasoTurnoActual;

    [Header("Map Sprites")]
    [SerializeField] private SpriteRenderer mapRenderer;
    [SerializeField] private Sprite albaMap;
    [SerializeField] private Sprite ocasoMap;

    private bool isTransitioning;

    public bool IsTransitioning => isTransitioning;
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }
    private void ActualizarMapa()
    {
        if (mapRenderer == null)
            return;

        mapRenderer.sprite = currentTimeOfDay == TimeOfDay.Alba
            ? albaMap
            : ocasoMap;
    }

    // ==========================================
    // START
    // ==========================================

    private void Start()
    {
        if (DeckHandManager.BlocksLegacyInput)
            return;
        currentRound = 1;

        firstRoundPriority =
            UnityEngine.Random.Range(0, 2) == 0
            ? PlayerTurn.Player1
            : PlayerTurn.Player2;

        StartCoroutine(IniciarRonda());
    }

    // ==========================================
    // ROUND
    // ==========================================
    private IEnumerator IniciarRonda()
    {
        isTransitioning = true;

        Debug.Log($"========== ROUND {currentRound} ==========");

        currentTimeOfDay = TimeOfDay.Alba;

        bool rondaImpar = currentRound % 2 == 1;

        currentPriority = rondaImpar
            ? firstRoundPriority
            : ObtenerOponente(firstRoundPriority);

        Debug.Log($"Round Priority: {currentPriority}");

        OnRoundStarted?.Invoke();

        yield return WaitForAbilities();

        yield return IniciarMomentoDelDia(
            TimeOfDay.Alba);
    }
    private IEnumerator FinalizarRonda()
    {
        Debug.Log($"ROUND {currentRound} ENDED");

        OnRoundEnded?.Invoke();

        yield return WaitForAbilities();

        currentRound++;

        yield return IniciarRonda();
    }
    // ==========================================
    // ALBA / OCASO
    // ==========================================
    private IEnumerator IniciarMomentoDelDia(
     TimeOfDay nuevoMomento)
    {
        isTransitioning = true;

        currentTimeOfDay = nuevoMomento;
        pasoTurnoActual = 1;

        ActualizarMapa();

        Debug.Log(
            $"START {currentTimeOfDay} | " +
            $"Round: {currentRound} | " +
            $"Priority: {currentPriority}"
        );

        OnTimeOfDayStarted?.Invoke();

        yield return WaitForAbilities();

        if (currentTimeOfDay == TimeOfDay.Alba)
        {
            OnAlbaStarted?.Invoke();
        }
        else
        {
            OnOcasoStarted?.Invoke();
        }

        yield return WaitForAbilities();

        isTransitioning = false;

        ActualizarEstadoTurno();
    }
    private IEnumerator FinalizarMomentoDelDia()
    {
        isTransitioning = true;

        Debug.Log($"END {currentTimeOfDay}");

        OnTimeOfDayEnded?.Invoke();

        yield return WaitForAbilities();

        if (currentTimeOfDay == TimeOfDay.Alba)
        {
            OnAlbaEnded?.Invoke();

            yield return WaitForAbilities();

            yield return IniciarMomentoDelDia(
                TimeOfDay.Ocaso);
        }
        else
        {
            OnOcasoEnded?.Invoke();

            yield return WaitForAbilities();

            yield return FinalizarRonda();
        }
    }
    // ==========================================
    // TURN ADVANCE
    // ==========================================

    [Button]
    public void AvanzarTurno()
    {
        if (DeckHandManager.BlocksLegacyInput || combatInProgress ||
            isFinishingCombat ||
            isTransitioning ||
            pasoTurnoActual == 5)
        {
            return;
        }

        if (BattleResolver.Instance != null &&
            BattleResolver.Instance.IsQueueBusy)
        {
            return;
        }

        if (SelectionManager.Instance != null &&
            SelectionManager.Instance.IsSelecting)
        {
            return;
        }

        OnFinDeTurno?.Invoke();

        pasoTurnoActual++;

        ActualizarEstadoTurno();
    }

    // ==========================================
    // TURN STATE
    // ==========================================

    private void ActualizarEstadoTurno()
    {
        PlayerTurn segundoJugador =
            ObtenerOponente(currentPriority);

        switch (pasoTurnoActual)
        {
            case 1:
                currentPhase = TurnPhase.TroopTurn;
                currentPlayerTurn = currentPriority;
                break;

            case 2:
                currentPhase = TurnPhase.TroopTurn;
                currentPlayerTurn = segundoJugador;
                break;

            case 3:
                currentPhase =
                    TurnPhase.SpellAndDomainTurn;

                currentPlayerTurn = currentPriority;
                break;

            case 4:
                currentPhase =
                    TurnPhase.SpellAndDomainTurn;

                currentPlayerTurn = segundoJugador;
                break;

            case 5:
                currentPhase = TurnPhase.CombatTurn;
                combatInProgress = true;
                Debug.Log(
                    $"Combat started - {currentTimeOfDay}"
                );

                OnFaseCombateIniciada?.Invoke();
                break;

        }
        OnPhaseChanged?.Invoke(currentPhase);

        Debug.Log(
            $"Round {currentRound} | " +
            $"{currentTimeOfDay} | " +
            $"Step {pasoTurnoActual} | " +
            $"Phase: {currentPhase} | " +
            $"Player: {currentPlayerTurn}"
        );
    }
    public void CompleteCombat()
    {
        if (!combatInProgress || pasoTurnoActual != 5)
            return;

        if (isFinishingCombat)
            return;

        isFinishingCombat = true;

        StartCoroutine(CompleteCombatRoutine());
    }
    private IEnumerator CompleteCombatRoutine()
    {
        BattleResolver resolver =
            GameManager.Instance?.Resolver;

        if (resolver != null)
        {
            yield return resolver.ResolveEndCombatEffects();
        }

        isTransitioning = true;

        combatInProgress = false;

        Debug.Log("Combat phase ended.");

        OnFinDelCombate?.Invoke();

        yield return WaitForAbilities();

        yield return FinalizarMomentoDelDia();

        isFinishingCombat = false;
    }
    // ==========================================
    // PRIORITY
    // ==========================================

    private PlayerTurn ObtenerOponente(PlayerTurn jugador)
    {
        return jugador == PlayerTurn.Player1
            ? PlayerTurn.Player2
            : PlayerTurn.Player1;
    }

    // ==========================================
    // TROOP REGISTRATION
    // ==========================================
    private IEnumerator WaitForAbilities()
    {
        BattleResolver resolver =
            GameManager.Instance?.Resolver;

        if (resolver != null)
        {
            yield return resolver.WaitUntilIdle();
        }
    }

}
