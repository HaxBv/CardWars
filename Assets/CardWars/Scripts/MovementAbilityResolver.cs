using System.Collections;
using UnityEngine;

public class MovementAbilityResolver
{

    // ==========================================
    // HUNTER
    // ==========================================
    public IEnumerator ResolveHunter(
        TroopInGame hunter,
        TroopInGame target)
    {
        if (!CanReact(hunter, target, AbilityPassive.Hunter))
            yield break;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            yield break;

        // Obtener el carril actual del enemigo.
        if (!board.TryGetTroopLocation(
            target, out _, out int targetLaneID, out _))
        {
            yield break;
        }

        LandLane destination = board.GetLane(targetLaneID);

        if (destination == null)
            yield break;

        int targetSlot = board.GetAutomaticSlot(
            hunter, destination);

        if (targetSlot == -1)
            yield break;

        if (board.MoveTroop(hunter, destination, targetSlot))
        {
            Debug.Log(
                $"HUNTER - {hunter.CardData.CardName} " +
                $"persigue a {target.CardData.CardName}"
            );
        }
    }

    // ==========================================
    // CHARM
    // ==========================================
    public IEnumerator ResolveCharm(
        TroopInGame charmer,
        TroopInGame target)
    {
        if (!CanReact(charmer, target, AbilityPassive.Charm))
            yield break;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            yield break;

        // Obtener el carril actual de Charm.
        if (!board.TryGetTroopLocation(
            charmer, out _, out int charmerLaneID, out _))
        {
            yield break;
        }

        LandLane destination = board.GetLane(charmerLaneID);

        if (destination == null)
            yield break;

        int targetSlot = board.GetAutomaticSlot(
            target, destination);

        if (targetSlot == -1)
            yield break;

        if (board.MoveTroop(target, destination, targetSlot))
        {
            Debug.Log(
                $"CHARM - {charmer.CardData.CardName} " +
                $"atrae a {target.CardData.CardName}"
            );
        }
    }
    // ==========================================
    // BLEEDING
    // ==========================================

    public IEnumerator ResolveBleeding(
        TroopInGame troop,
        int damage)
    {
        if (troop == null || !troop.IsAlive)
            yield break;

        if (damage <= 0)
            yield break;

        troop.TakeDamage(damage, triggersBurn: false);

        Debug.Log(
            $"BLEEDING - {troop.CardData.CardName} " +
            $"recibe {damage} de daño por movimiento."
        );
    }

    private bool CanReact(
        TroopInGame source,
        TroopInGame target,
        AbilityPassive passive)
    {
        if (source == null || target == null)
            return false;

        if (!source.IsAlive || !target.IsAlive)
            return false;

        if (source.IsAlly == target.IsAlly)
            return false;

        if (!source.HasPassive(passive))
            return false;

        return true;
    }
}