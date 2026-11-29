
using Sirenix.OdinInspector;
using System;
using System.Collections.Generic;
using UnityEngine;

public class BoardManager : MonoBehaviour
{
    public static BoardManager Instance;

    [Header("BOARD")]
    public LandLane SelectedLane;

    private Dictionary<GameObject, TroopInfo> activeTroops = new();
    private Dictionary<int, LandLane> lanes = new();

    public static event Action<GameObject> OnTroopDeployed;
    public static event Action<GameObject> OnTroopDied;

    public static event Action<GameObject, int, int> OnTroopMoved;

    public static event Action OnCombatStarted;
    public static event Action OnCombatEnded;

    public static event Action<GameObject> OnTroopRemoved;

    [Header("OBJECT POOL")]
    [SerializeField] private Transform TroopPool;

    private Stack<GameObject> pooledTroops = new Stack<GameObject>();
    private class TroopInfo
    {
        public TroopCardData CardData;
        public int LaneID;
        public bool IsAlly;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
        RegisterLanes();
    }

    private void RegisterLanes()
    {
        lanes.Clear();

        LandLane[] boardLanes =
            FindObjectsByType<LandLane>(FindObjectsSortMode.None);

        foreach (LandLane lane in boardLanes)
        {
            if (lanes.ContainsKey(lane.LaneID))
            {
                Debug.LogError($"LaneID duplicado: {lane.LaneID}");
                continue;
            }

            lanes.Add(lane.LaneID, lane);
        }

        Debug.Log($"BOARD - {lanes.Count} carriles registrados.");
    }
    public LandLane GetLane(int laneID)
    {
        return lanes.TryGetValue(laneID, out LandLane lane)
            ? lane
            : null;
    } 


    // =========================================
    // OBJECT POOLING
    // =========================================

    public GameObject GetTroopFromPool(
        GameObject prefab,
        Vector3 position,
        Transform parent)
    {
        if (prefab == null)
            return null;

        GameObject troop;

        if (pooledTroops.Count > 0)
        {
            // Reutilizar una tropa existente.
            troop = pooledTroops.Pop();

            troop.transform.SetParent(parent);
            troop.transform.SetPositionAndRotation(
                position,
                Quaternion.identity
            );

            troop.SetActive(true);
        }
        else
        {
            // Crear una nueva si el pool está vacío.
            troop = Instantiate(
                prefab,
                position,
                Quaternion.identity,
                parent
            );
        }

        return troop;
    }

    public void ReturnTroopToPool(GameObject troop)
    {
        if (troop == null)
            return;

        troop.SetActive(false);
        troop.transform.SetParent(TroopPool, false);

        pooledTroops.Push(troop);
    }

    public bool TryGetTroopData(
    GameObject troopObject,
    out TroopCardData cardData)
    {
        cardData = null;

        if (troopObject == null)
            return false;

        Transform current = troopObject.transform;

        while (current != null)
        {
            if (activeTroops.TryGetValue(
                current.gameObject, out TroopInfo info))
            {
                cardData = info.CardData;
                return true;
            }

            current = current.parent;
        }

        return false;
    }
    // Registrar una tropa cuando entra al tablero.
    public void RegisterTroop(
        GameObject troop,
        TroopCardData cardData,
        int laneID,
        bool isAlly)
    {
        if (troop == null || cardData == null)
            return;

        activeTroops[troop] = new TroopInfo
        {
            CardData = cardData,
            LaneID = laneID,
            IsAlly = isAlly
        };
    }

    // Quitar una tropa cuando muere o abandona el tablero.
    public void UnregisterTroop(GameObject troop)
    {
        if (troop == null)
            return;

        if (activeTroops.Remove(troop))
        {
            OnTroopRemoved?.Invoke(troop);
        }
    }

    // Comprobar si una carta posee Team.
    public bool HasTeam(CardInstance card)
    {
        return card is TroopCardInstance troop &&
               troop.HasPassive(AbilityPassive.Team);
    }

    // Comprobar si alguna tropa del bando tiene Team en ese carril.
    public bool HasTeamInLane(int laneID, bool isAlly)
    {
        foreach (var entry in activeTroops)
        {
            if (entry.Key == null)
                continue;

            TroopInfo info = entry.Value;

            if (info.LaneID != laneID || info.IsAlly != isAlly)
                continue;

            TroopInGame troop = entry.Key.GetComponentInChildren<TroopInGame>();

            if (troop != null &&
                troop.HasPassive(AbilityPassive.Team))
            {
                return true;
            }
        }

        return false;
    }
    public void UpdateTroopLane(GameObject troop, int newLaneID)
    {
        if (troop == null)
            return;

        if (!activeTroops.TryGetValue(troop, out TroopInfo info))
            return;

        int oldLaneID = info.LaneID;

        if (oldLaneID == newLaneID)
            return;

        info.LaneID = newLaneID;

        OnTroopMoved?.Invoke(troop, oldLaneID, newLaneID);
    }

    // Determinar si dos tropas pueden compartir carril.
    public bool CanShareLane(
     CardInstance incomingCard,
     int laneID,
     bool isAlly)
    {
        return HasTeam(incomingCard) ||
               HasTeamInLane(laneID, isAlly);
    }

    // Registrar el carril que estamos seleccionando.
    public void SetSelectedLane(LandLane lane)
    {
        SelectedLane = lane;
    }
    public bool TryGetTroopLocation(
    TroopInGame troop,
    out GameObject troopRoot,
    out int laneID,
    out bool isAlly)
    {
        troopRoot = null;
        laneID = -1;
        isAlly = false;

        if (troop == null)
            return false;

        Transform current = troop.transform;

        while (current != null)
        {
            if (activeTroops.TryGetValue(
                current.gameObject, out TroopInfo info))
            {
                troopRoot = current.gameObject;
                laneID = info.LaneID;
                isAlly = info.IsAlly;

                return true;
            }

            current = current.parent;
        }

        return false;
    }
    public bool CanMoveTroop(
     TroopInGame troop,
     LandLane destination,
     int targetSlot)
    {
        if (troop == null || destination == null)
            return false;

        if (!troop.IsAlive)
            return false;

        if (targetSlot != 1 && targetSlot != 2)
            return false;

        if (!TryGetTroopLocation(
            troop,
            out _,
            out int originLaneID,
            out bool isAlly))
        {
            return false;
        }

        // Prohibir movimientos dentro del mismo carril.
        if (originLaneID == destination.LaneID)
            return false;

        // Validar compatibilidad con el terreno.
        if (!destination.CanDeployOnTerrain(troop))
            return false;

        GameObject firstTroop =
            destination.GetTroop(isAlly, 1);

        GameObject secondTroop =
            destination.GetTroop(isAlly, 2);

        // Carril lleno.
        if (firstTroop != null && secondTroop != null)
            return false;

        // Carril vacío.
        if (firstTroop == null && secondTroop == null)
            return targetSlot == 1;

        // Carril ocupado por una tropa.
        GameObject existingRoot =
            firstTroop != null ? firstTroop : secondTroop;

        TroopInGame existingTroop =
            existingRoot.GetComponentInChildren<TroopInGame>();

        if (existingTroop == null)
            return false;

        // Permitir ambos slots si alguna tropa tiene Team.
        return troop.HasPassive(AbilityPassive.Team) ||
               existingTroop.HasPassive(AbilityPassive.Team);
    }
    public LandLane GetTroopLane(TroopInGame troop)
    {
        if (!TryGetTroopLocation(
            troop,
            out _,
            out int laneID,
            out _))
        {
            return null;
        }

        return GetLane(laneID);
    }
    public int GetAutomaticSlot(
    TroopInGame troop,
    LandLane destination)
    {
        if (CanMoveTroop(troop, destination, 2))
            return 2;

        if (CanMoveTroop(troop, destination, 1))
            return 1;

        return -1;
    }
    public bool MoveTroop(
    TroopInGame troop,
    LandLane destination,
    int targetSlot)
    {
        // 1. Validar el movimiento.
        if (!CanMoveTroop(troop, destination, targetSlot))
            return false;

        // 2. Obtener la ubicación actual.
        if (!TryGetTroopLocation(
            troop,
            out GameObject troopRoot,
            out int originLaneID,
            out bool isAlly))
        {
            return false;
        }

        LandLane origin = GetLane(originLaneID);

        if (origin == null)
            return false;

        // 3. Guardar el slot original.
        int originSlot;

        if (origin.GetTroop(isAlly, 1) == troopRoot)
            originSlot = 1;

        else if (origin.GetTroop(isAlly, 2) == troopRoot)
            originSlot = 2;

        else
            return false;

        // 4. Liberar el slot original.
        if (!origin.DetachTroop(troopRoot))
            return false;

        // 5. Colocar la tropa en el destino.
        if (!destination.AttachTroop(
            troopRoot, isAlly, targetSlot))
        {
            // Restaurar la posición si falla el movimiento.
            if (!origin.AttachTroop(
                troopRoot, isAlly, originSlot))
            {
                Debug.LogError(
                    "MOVE - No se pudo restaurar la tropa."
                );
            }

            return false;
        }

        // 6. Actualizar el registro y notificar el movimiento.
        UpdateTroopLane(troopRoot, destination.LaneID);

        Debug.Log(
            $"MOVE - {troop.CardData.name}: " +
            $"Lane {originLaneID} Slot {originSlot} -> " +
            $"Lane {destination.LaneID} Slot {targetSlot}"
        );

        return true;
    }
    public IEnumerable<LandLane> GetOrderedLanes()
    {
        for (int laneID = 1; laneID <= 8; laneID++)
        {
            LandLane lane = GetLane(laneID);

            if (lane != null)
                yield return lane;
        }
    }
    [Button("Test Move Troop")]
    private void TestMoveTroop(
    TroopInGame troop,
    int destinationLaneID,
    int targetSlot)
    {
        LandLane destination = GetLane(destinationLaneID);

        bool success = MoveTroop(
            troop,
            destination,
            targetSlot
        );

        Debug.Log($"TEST MOVE - Success: {success}");
    }
    [Button("Validate Board")]
    private void ValidateBoard()
    {
        HashSet<GameObject> foundTroops = new();
        int errors = 0;

        foreach (LandLane lane in lanes.Values)
        {
            foreach (bool isAlly in new[] { true, false })
            {
                for (int slot = 1; slot <= 2; slot++)
                {
                    GameObject root = lane.GetTroop(isAlly, slot);

                    string location =
                        $"Lane {lane.LaneID} | " +
                        $"{(isAlly ? "Ally" : "Enemy")} | " +
                        $"Slot {slot}";

                    if (root == null)
                        continue;

                    if (!root.activeInHierarchy)
                    {
                        Debug.LogError(
                            $"{location}: Tropa inactiva.", root);
                        errors++;
                    }

                    if (root.transform.parent != lane.TroopsContainer)
                    {
                        Debug.LogError(
                            $"{location}: Padre incorrecto.", root);
                        errors++;
                    }

                    if (!foundTroops.Add(root))
                    {
                        Debug.LogError(
                            $"{location}: Tropa duplicada.", root);
                        errors++;
                    }

                    if (!activeTroops.TryGetValue(
                        root, out TroopInfo info))
                    {
                        Debug.LogError(
                            $"{location}: Tropa no registrada.", root);
                        errors++;
                    }
                    else if (info.LaneID != lane.LaneID ||
                             info.IsAlly != isAlly)
                    {
                        Debug.LogError(
                            $"{location}: Registro incorrecto.", root);
                        errors++;
                    }

                    if (pooledTroops.Contains(root))
                    {
                        Debug.LogError(
                            $"{location}: Tropa presente en el pool.", root);
                        errors++;
                    }
                }
            }
        }

        foreach (var entry in activeTroops)
        {
            if (entry.Key == null || !foundTroops.Contains(entry.Key))
            {
                Debug.LogError(
                    $"Tropa registrada sin slot. Lane {entry.Value.LaneID}");
                errors++;
            }
        }

        Debug.Log($"BOARD VALIDATION - Errors: {errors}");
    }
}
