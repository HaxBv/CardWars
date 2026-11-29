using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("MANAGERS")]
    [SerializeField] private BoardManager boardManager;
    [SerializeField] private CombatManager combatManager;
    [SerializeField] private BattleResolver battleResolver;

    [Header("TEAMS")]
    [SerializeField] private bool player1UsesAllySide = true;
    [Header("DATABASE")]
    [SerializeField] private CardDataBase cardDataBase;

    // Determina qué bando tiene la prioridad.
    public bool AllyHasPriority =>
        PhasesSystem.Instance != null &&
        (PhasesSystem.Instance.CurrentPriority == PlayerTurn.Player1)
        == player1UsesAllySide;

    public BoardManager Board => boardManager;
    public CombatManager Combat => combatManager;
    public BattleResolver Resolver => battleResolver;

    public CardDataBase Database => cardDataBase;
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
            Destroy(gameObject);
    }
}