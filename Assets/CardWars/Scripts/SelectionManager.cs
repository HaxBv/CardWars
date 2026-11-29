using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class SelectionManager : MonoBehaviour
{
    public static SelectionManager Instance { get; private set; }

    private readonly List<TroopInGame> selectableTroops = new();



    public SelectionMode CurrentMode { get; private set; }
     = SelectionMode.None;

    public bool IsSelecting =>
        CurrentMode != SelectionMode.None;

    public TroopInGame SelectedTroop { get; private set; }
    private LandLane hoveredLane;
private int hoveredSlot = -1;

private int slotSelectionStartFrame;
    public IReadOnlyList<TroopInGame> SelectableTroops =>
        selectableTroops;

    public static event Action<bool> OnSelectionStateChanged;
    public event Action<TroopInGame> OnTroopSelected;
    public event Action<LandLane, int> OnSlotSelected;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }
    private void OnEnable()
    {
        BoardManager.OnTroopRemoved += HandleTroopRemoved;
    }
    private void OnDisable()
    {
        BoardManager.OnTroopRemoved -= HandleTroopRemoved;

        CancelSelection();
    }
    private void HandleTroopRemoved(GameObject troopRoot)
    {
        if (!IsSelecting || troopRoot == null)
            return;

        TroopInGame troop =
            troopRoot.GetComponentInChildren<TroopInGame>(true);

        if (troop == null)
            return;

        // Si la tropa elegida abandona el tablero,
        // cancelar la selección de destino.
        if (CurrentMode == SelectionMode.Slot)
        {
            if (troop == SelectedTroop)
            {
                CancelSelection();
            }
            else
            {
                BeginSlotSelection(SelectedTroop);
            }

            return;
        }

        if (!selectableTroops.Remove(troop))
            return;

        SetTroopOutline(troop, false);

        Debug.Log(
            $"SELECTION - Removed: {troop.CardData.CardName}"
        );

        if (selectableTroops.Count == 0)
        {
            CancelSelection();
        }
    }
    public bool CanSelectTroop(TroopInGame troop)
    {
        return CurrentMode == SelectionMode.Troop &&
               troop != null &&
               troop.IsAlive &&
               troop.gameObject.activeInHierarchy &&
               selectableTroops.Contains(troop);
    }
    public bool TrySelectTroop(TroopInGame troop)
    {
        if (!CanSelectTroop(troop))
            return false;

        ClearTroopSelection();

        SelectedTroop = troop;
        
        Debug.Log(
            $"SELECTION - Selected: {troop.CardData.CardName}"
        );

        try
        {
            OnTroopSelected?.Invoke(troop);
        }
        finally
        {
            // Finalizar únicamente si el efecto
            // no inició otra etapa de selección.
            if (CurrentMode == SelectionMode.Troop &&
                SelectedTroop == troop)
            {
                CancelSelection();
            }
        }

        return true;
    }
    private void SetSelectionMode(SelectionMode mode)
    {
        if (CurrentMode == mode)
            return;

        bool wasSelecting = IsSelecting;

        CurrentMode = mode;

        if (wasSelecting != IsSelecting)
        {
            OnSelectionStateChanged?.Invoke(IsSelecting);
        }
    }
    private void ClearTroopSelection()
    {
        foreach (TroopInGame troop in selectableTroops)
        {
            SetTroopOutline(troop, false);
        }

        selectableTroops.Clear();

        SetTroopOutline(SelectedTroop, false);

        SelectedTroop = null;
    }
    public void BeginSelection(
     IEnumerable<TroopInGame> candidates)
    {
        if (CurrentMode == SelectionMode.Slot)
            ClearSlotSelection();
        ClearTroopSelection();

        if (candidates != null)
        {
            foreach (TroopInGame troop in candidates)
            {
                if (troop == null ||
                    !troop.IsAlive ||
                    !troop.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (selectableTroops.Contains(troop))
                    continue;

                selectableTroops.Add(troop);

                SetTroopOutline(troop, true);
            }
        }

        SetSelectionMode(
            selectableTroops.Count > 0
                ? SelectionMode.Troop
                : SelectionMode.None
        );

        if (IsSelecting)
            CardInspector.Instance?.Close();

        Debug.Log(
            $"SELECTION - {selectableTroops.Count} valid troops."
        );
    }
    public bool BeginSlotSelection(TroopInGame troop)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null ||
            troop == null ||
            !troop.IsAlive ||
            !troop.gameObject.activeInHierarchy)
        {
            CancelSelection();
            return false;
        }

        ClearTroopSelection();

        bool hasValidSlot = false;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            lane.ShowMovementSlots(troop);

            if (board.CanMoveTroop(troop, lane, 1) ||
                board.CanMoveTroop(troop, lane, 2))
            {
                hasValidSlot = true;
            }
        }

        if (!hasValidSlot)
        {
            ClearSlotSelection();
            CancelSelection();
            return false;
        }

        SelectedTroop = troop;

        SetTroopOutline(troop, true);

        SetSelectionMode(SelectionMode.Slot);
        hoveredLane = null;
        hoveredSlot = -1;

        slotSelectionStartFrame = Time.frameCount;

        CardInspector.Instance?.Close();

        return true;
    }
    private void ClearSlotSelection()
    {
        hoveredLane = null;
        hoveredSlot = -1;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            lane.HideHighlight();
        }
    }
    public void CancelSelection()
    {
        if (CurrentMode == SelectionMode.Slot)
            ClearSlotSelection();

        ClearTroopSelection();

        SetSelectionMode(SelectionMode.None);
    }

    private void SetTroopOutline(
        TroopInGame troop, bool enabled)
    {
        if (troop == null)
            return;

        TroopDisplay display =
            troop.GetComponentInChildren<TroopDisplay>();

        if (display == null)
            return;

        if (enabled)
            display.ShowOutline();
        else
            display.HideOutline();
    }
    private void Update()
    {
        if (CurrentMode != SelectionMode.Slot)
            return;

        if (SelectedTroop == null || !SelectedTroop.IsAlive)
        {
            CancelSelection();
            return;
        }

        Mouse mouse = Mouse.current;
        Camera mainCamera = Camera.main;

        if (mouse == null || mainCamera == null)
            return;

        Vector2 mousePosition = mouse.position.ReadValue();

        Vector3 screenPosition = new Vector3(
            mousePosition.x,
            mousePosition.y,
            Mathf.Abs(mainCamera.transform.position.z)
        );

        Vector2 worldPosition =
            mainCamera.ScreenToWorldPoint(screenPosition);

        UpdateSlotHover(worldPosition);

        if (Time.frameCount == slotSelectionStartFrame)
            return;

        if (mouse.leftButton.wasPressedThisFrame &&
            hoveredLane != null &&
            hoveredSlot != -1)
        {
            TrySelectSlot(hoveredLane, hoveredSlot);
        }
    }
    private void UpdateSlotHover(Vector2 worldPosition)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null)
            return;

        hoveredLane = null;
        hoveredSlot = -1;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            int slot = lane.UpdateMovementSlotHighlight(
                SelectedTroop,
                worldPosition
            );

            if (slot == -1)
                continue;

            hoveredLane = lane;
            hoveredSlot = slot;
        }
    }
    public bool TrySelectSlot(LandLane lane, int slot)
    {
        if (CurrentMode != SelectionMode.Slot)
            return false;

        BoardManager board = BoardManager.Instance;

        if (board == null ||
            SelectedTroop == null ||
            !SelectedTroop.IsAlive ||
            lane == null)
        {
            return false;
        }

        if (!board.CanMoveTroop(SelectedTroop, lane, slot))
            return false;

        TroopInGame troop = SelectedTroop;

        Debug.Log(
            $"SELECTION - Lane {lane.LaneID}, Slot {slot}"
        );

        try
        {
            OnSlotSelected?.Invoke(lane, slot);
        }
        finally
        {
            if (CurrentMode == SelectionMode.Slot &&
                SelectedTroop == troop)
            {
                CancelSelection();
            }
        }

        return true;
    }
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}