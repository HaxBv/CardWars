
using System.Collections.Generic;
using UnityEngine;

public class AttackBuilder
{
    // ==========================================
    // TARGET SELECTION
    // ==========================================

    public TroopInGame FindTarget(
        LandLane lane,
        bool attackerIsAlly,
        out int targetSlot)
    {
        targetSlot = 0;

        // SecondSlot es el slot adelantado.
        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject enemyRoot =
                lane.GetTroop(!attackerIsAlly, slot);

            if (enemyRoot == null)
                continue;

            TroopInGame enemy =
                enemyRoot.GetComponentInChildren<TroopInGame>();

            if (enemy == null || !enemy.IsAlive)
                continue;

            targetSlot = slot;
            return enemy;
        }

        // Sin tropas enemigas: portal.
        return null;
    }

    // ==========================================
    // BUILD NORMAL ATTACKS
    // ==========================================

    public void AddSideAttacks(
        LandLane lane,
        bool isAlly,
        List<AttackOrder> attacks)
    {
        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject root = lane.GetTroop(isAlly, slot);

            if (root == null)
                continue;

            TroopInGame troop =
                root.GetComponentInChildren<TroopInGame>();

            TroopDisplay display =
                root.GetComponentInChildren<TroopDisplay>();

            if (troop == null ||
                display == null ||
                display.TroopAnimator == null)
            {
                continue;
            }

            bool canNormalAttack = troop.CanAttack;

            bool canOverstrike =
                troop.CardInstance != null &&
                troop.IsAlive &&
                troop.HasPassive(AbilityPassive.Overstrike) &&
                troop.CurrentOverstrike > 0;

            if (!canNormalAttack && !canOverstrike)
                continue;

            AttackOrder attack = BuildAttack(
                troop,
                lane,
                root,
                display,
                slot
            );

            if (attack != null)
                attacks.Add(attack);
        }
    }

    // ==========================================
    // BUILD SINGLE ATTACK
    // ==========================================

    public AttackOrder BuildAttack(
        TroopInGame attacker,
        LandLane lane,
        GameObject root,
        TroopDisplay display,
        int slot = 0)
    {
        if (attacker == null ||
            lane == null ||
            root == null ||
            display == null)
        {
            return null;
        }

        int targetSlot;

        TroopInGame target = FindTarget(
            lane,
            attacker.IsAlly,
            out targetSlot
        );

        Transform portalPoint = null;
        Portals portalTarget = null;

        if (target == null)
        {
            portalPoint = lane.GetPortalAttackPoint(
                attacker.IsAlly
            );

            if (portalPoint != null)
            {
                portalTarget =
                    portalPoint.GetComponentInParent<Portals>();
            }
        }

        return new AttackOrder
        {
            Root = root,
            Attacker = attacker,
            Target = target,
            Display = display,

            Slot = slot,
            TargetSlot = targetSlot,
            Damage = attacker.CurrentAttack,

            HomePosition = root.transform.position,

            PortalAttackPoint = portalPoint,
            PortalTarget = portalTarget,

            Lane = lane
        };
    }
}
