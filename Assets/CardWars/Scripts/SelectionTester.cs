using Sirenix.OdinInspector;
using UnityEngine;

public class SelectionTester : MonoBehaviour
{
    [Header("SELECTION TEST")]
    [SerializeField] private bool sourceIsAlly = true;
    [SerializeField] private SelectionSide side = SelectionSide.Enemy;

    [Header("DAMAGE TEST")]
    [SerializeField, Min(1)] private int damage = 3;

    private readonly TargetResolver targetResolver = new();

    // ==========================================
    // BASIC SELECTION
    // ==========================================

    [Button("Start Selection")]
    private void TestSelection()
    {
        if (SelectionManager.Instance == null)
            return;

        ClearSelectionCallbacks();

        var candidates = targetResolver.GetValidTroops(
            side, sourceIsAlly);

        SelectionManager.Instance.BeginSelection(candidates);
    }

    // ==========================================
    // DEAL DAMAGE
    // ==========================================

    [Button("Select Target - Deal Damage")]
    private void TestDealDamage()
    {
        SelectionManager selection = SelectionManager.Instance;

        if (selection == null)
            return;

        ClearSelectionCallbacks();

        var candidates = targetResolver.GetValidTroops(
            side, sourceIsAlly);

        selection.BeginSelection(candidates);

        if (selection.IsSelecting)
            selection.OnTroopSelected += HandleDamageTarget;
    }

    private void HandleDamageTarget(TroopInGame troop)
    {
        ClearSelectionCallbacks();

        if (troop == null || !troop.IsAlive)
            return;

        troop.TakeDamage(damage);
    }

    // ==========================================
    // DESTROY
    // ==========================================

    [Button("Select Target - Destroy")]
    private void TestDestroy()
    {
        SelectionManager selection = SelectionManager.Instance;

        if (selection == null)
            return;

        ClearSelectionCallbacks();

        var candidates = targetResolver.GetValidTroops(
            side, sourceIsAlly);

        selection.BeginSelection(candidates);

        if (selection.IsSelecting)
            selection.OnTroopSelected += HandleDestroyTarget;
    }
    private void HandleDestroyTarget(TroopInGame troop)
    {
        ClearSelectionCallbacks();

        if (troop == null || !troop.IsAlive)
            return;

        troop.DestroyTroop();
    }
    // ==========================================
    // MOVE
    // ==========================================

    [Button("Select Target - Move")]
    private void TestMove()
    {
        SelectionManager selection = SelectionManager.Instance;

        if (selection == null)
            return;

        ClearSelectionCallbacks();

        var candidates = targetResolver.GetMovableTroops(
            side, sourceIsAlly);

        selection.BeginSelection(candidates);

        if (selection.IsSelecting)
            selection.OnTroopSelected += HandleMoveTarget;
    }
    private void HandleMoveTarget(TroopInGame troop)
    {
        ClearSelectionCallbacks();

        SelectionManager selection = SelectionManager.Instance;

        if (selection == null ||
            troop == null ||
            !troop.IsAlive)
        {
            return;
        }

        if (selection.BeginSlotSelection(troop))
        {
            selection.OnSlotSelected += HandleMoveDestination;
        }
    }
    private void HandleMoveDestination(LandLane lane, int slot)
    {
        SelectionManager selection = SelectionManager.Instance;

        if (selection == null)
            return;

        TroopInGame troop = selection.SelectedTroop;

        ClearSelectionCallbacks();

        if (troop == null || !troop.IsAlive)
            return;

        BoardManager board = GameManager.Instance.Board;

        if (board == null)
            return;

        board.MoveTroop(troop, lane, slot);
    }


    // ==========================================
    // CANCEL SELECTION
    // ==========================================

    [Button("Cancel Selection")]
    private void CancelSelection()
    {
        ClearSelectionCallbacks();

        SelectionManager.Instance?.CancelSelection();
    }

    // ==========================================
    // CALLBACK CLEANUP
    // ==========================================

    private void ClearSelectionCallbacks()
    {
        SelectionManager selection = SelectionManager.Instance;

        if (selection == null)
            return;

        selection.OnTroopSelected -= HandleDamageTarget;
        selection.OnTroopSelected -= HandleDestroyTarget;
        selection.OnTroopSelected -= HandleMoveTarget;
    }

    private void OnDisable()
    {
        ClearSelectionCallbacks();
    }
}