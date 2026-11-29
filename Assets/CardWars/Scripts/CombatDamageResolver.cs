
using UnityEngine;

public class CombatDamageResolver
{
    // ==========================================
    // MAIN ATTACK IMPACT
    // ==========================================

    public bool ApplyAttackImpact(AttackOrder attack)
    {
        if (attack == null || attack.Attacker == null)
            return false;

        TroopInGame attacker = attack.Attacker;
        bool causedFrenzy = false;

        if (attacker.HasPassive(AbilityPassive.PiercingAttack))
        {
            causedFrenzy |= ApplyPiercingAttack(
                attack,
                attack.Lane
            );

            if (attacker.HasPassive(AbilityPassive.AreaDamage))
                causedFrenzy |= ApplyAreaDamage(attack);

            return causedFrenzy;
        }

        if (attacker.HasPassive(AbilityPassive.AreaDamage))
            causedFrenzy |= ApplyAreaDamage(attack);

        if (attack.Target != null)
        {
            causedFrenzy |= ApplyTroopImpact(
                attacker,
                attack.Target,
                attack.Damage
            );
        }
        else if (attack.PortalTarget != null)
        {
            attack.PortalTarget.TakeDamage(attack.Damage);

            Debug.Log(
                $"{attacker.CardData.CardName} attacks " +
                $"{attack.PortalTarget.gameObject.name} " +
                $"for {attack.Damage} damage. " +
                $"HP: {attack.PortalTarget.CurrentHealth}"
            );
        }
        else
        {
            Debug.LogWarning(
                $"No se encontró un objetivo válido para " +
                $"{attacker.CardData.CardName}"
            );
        }

        return causedFrenzy;
    }

    // ==========================================
    // INDIVIDUAL TROOP IMPACT
    // ==========================================
    private bool ApplyTroopImpact(
     TroopInGame attacker,
     TroopInGame target,
     int damage)
    {
        if (attacker == null || target == null)
            return false;

        if (!target.IsAlive)
            return false;

        int previousHealth = target.CurrentHealth;
        int previousShield = target.CurrentShield;

        target.TakeDamage(damage, attacker);

        bool dealtHealthDamage =
            target.CurrentHealth < previousHealth;

        bool dealtShieldDamage =
            target.CurrentShield < previousShield;

        bool dealtEffectiveDamage =
            dealtHealthDamage || dealtShieldDamage;

        if (dealtHealthDamage && target.IsAlive)
        {
            if (attacker.HasPassive(AbilityPassive.Lethal))
                ApplyLethalAttack(attacker, target);
        }

        bool causedFrenzy = RegisterFrenzyKill(
            attacker,
            target,
            previousHealth
        );

        if (target.IsAlive)
        {
            // Requieren daño efectivo al HP.
            if (dealtHealthDamage)
            {
                if (attacker.HasPassive(AbilityPassive.BleedingAttack))
                    ApplyBleedingAttack(attacker, target);

                if (attacker.HasPassive(AbilityPassive.Poison))
                    ApplyPoisonAttack(attacker, target);
            }
            // Requieren daño efectivo al HP o SHIELD.
            if (dealtEffectiveDamage)
            {
                if (attacker.HasPassive(AbilityPassive.Freeze))
                {
                    target.ApplyFrost(1);

                    Debug.Log(
                        $"{target.CardData.CardName} received 1 Frost."
                    );
                }

                if (attacker.HasPassive(AbilityPassive.Burn))
                    ApplyBurnAttack(attacker, target);
            }
        }

        Debug.Log(
            $"{attacker.CardData.CardName} attacks " +
            $"{target.CardData.CardName} " +
            $"for {damage} damage. " +
            $"HP: {target.CurrentHealth}"
        );

        return causedFrenzy;
    }
    // ==========================================
    // FRENZY KILL REGISTER
    // ==========================================

    private bool RegisterFrenzyKill(
        TroopInGame attacker,
        TroopInGame target,
        int previousHealth)
    {
        if (attacker == null || target == null)
            return false;

        if (!attacker.HasPassive(AbilityPassive.Frenzy))
            return false;

        if (previousHealth > 0 && target.CurrentHealth <= 0)
        {
            Debug.Log(
                $"FRENZY - {attacker.CardData.CardName} " +
                $"derrotó a {target.CardData.CardName}"
            );

            return true;
        }

        return false;
    }

    // ==========================================
    // PIERCING ATTACK
    // ==========================================

    private bool ApplyPiercingAttack(
        AttackOrder attack,
        LandLane lane)
    {
        if (lane == null || attack.Attacker == null)
            return false;

        bool causedFrenzy = false;
        bool enemyIsAlly = !attack.Attacker.IsAlly;

        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject enemyRoot =
                lane.GetTroop(enemyIsAlly, slot);

            if (enemyRoot == null)
                continue;

            TroopInGame enemy =
                enemyRoot.GetComponentInChildren<TroopInGame>();

            if (enemy == null || !enemy.IsAlive)
                continue;

            causedFrenzy |= ApplyTroopImpact(
                attack.Attacker,
                enemy,
                attack.Damage
            );
        }

        Transform portalPoint =
            lane.GetPortalAttackPoint(
                attack.Attacker.IsAlly
            );

        if (portalPoint != null)
        {
            Portals portal =
                portalPoint.GetComponentInParent<Portals>();

            if (portal != null)
                portal.TakeDamage(attack.Damage);
        }

        return causedFrenzy;
    }

    // ==========================================
    // AREA DAMAGE
    // ==========================================

    private bool ApplyAreaDamage(AttackOrder attack)
    {
        if (attack.Lane == null || attack.Attacker == null)
            return false;

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return false;

        bool causedFrenzy = false;

        int areaDamage = Mathf.CeilToInt(attack.Damage / 2f);

        int currentLaneID = attack.Lane.LaneID;

        bool enemyIsAlly = !attack.Attacker.IsAlly;

        int targetSlot = attack.TargetSlot == 2 ? 2 : 1;

        // Consultar los dos carriles adyacentes.
        for (int offset = -1; offset <= 1; offset += 2)
        {
            LandLane lane = board.GetLane(
                currentLaneID + offset
            );

            if (lane == null)
                continue;

            GameObject enemyRoot = lane.GetTroop(
                enemyIsAlly,
                targetSlot
            );

            if (enemyRoot == null)
                continue;

            TroopInGame enemy =
                enemyRoot.GetComponentInChildren<TroopInGame>();

            if (enemy == null || !enemy.IsAlive)
                continue;

            causedFrenzy |= ApplyTroopImpact(
                attack.Attacker,
                enemy,
                areaDamage
            );

            Debug.Log(
                $"AREA DAMAGE - Lane {lane.LaneID}, " +
                $"Slot {targetSlot}: " +
                $"{enemy.CardData.CardName}."
            );
        }

        return causedFrenzy;
    }
    // ==========================================
    // BLEEDING ATTACK
    // ==========================================
    private void ApplyBleedingAttack(
    TroopInGame attacker,
    TroopInGame target)
    {
        if (attacker == null || target == null)
            return;

        if (!target.IsAlive)
            return;

        target.ApplyBleeding();

        Debug.Log(
            $"BLEEDING - {attacker.CardData.CardName} " +
            $"aplicó sangrado a {target.CardData.CardName}"
        );
    }


    // ==========================================
    // POISON ATTACK
    // ==========================================
    private void ApplyPoisonAttack(
    TroopInGame attacker,
    TroopInGame target)
    {
        if (attacker == null || target == null)
            return;

        if (!target.IsAlive)
            return;

        int poisonAmount = attacker.CurrentAttack;

        if (poisonAmount <= 0)
            return;

        target.ApplyPoison(poisonAmount);

        Debug.Log(
            $"POISON - {target.CardData.CardName} " +
            $"received {poisonAmount} Poison."
        );
    }
    // ==========================================
    // BURN ATTACK
    // ==========================================
    private void ApplyBurnAttack(
    TroopInGame attacker,
    TroopInGame target)
    {
        if (attacker == null || target == null)
            return;

        if (!target.IsAlive)
            return;

        int burnAmount = attacker.CurrentBurn;

        if (burnAmount <= 0)
            return;

        target.ApplyBurn(burnAmount);

        Debug.Log(
            $"BURN - {target.CardData.CardName} " +
            $"received {burnAmount} Burn."
        );
    }
    // ==========================================
    // LETHAL ATTACK
    // ==========================================
    private void ApplyLethalAttack(
    TroopInGame attacker,
    TroopInGame target)
    {
        if (attacker == null || target == null)
            return;

        if (!target.IsAlive)
            return;

        target.DestroyTroop(attacker);

        Debug.Log(
            $"LETHAL - {target.CardData.CardName} was eliminated."
        );
    }
}
