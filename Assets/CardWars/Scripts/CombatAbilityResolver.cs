
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CombatAbilityResolver
{
    private readonly float maxAttackWait;

    public CombatAbilityResolver(float maxAttackWait)
    {
        this.maxAttackWait = maxAttackWait;
    }

    // ==========================================
    // OVERSTRIKE
    // ==========================================

    public IEnumerator ResolveOverstrike(
        List<AttackOrder> attacks)
    {
        foreach (AttackOrder attack in attacks)
        {
            TroopInGame attacker = attack.Attacker;
            TroopDisplay display = attack.Display;

            if (attacker == null || display == null)
                continue;

            if (!attacker.HasPassive(AbilityPassive.Overstrike) ||
                attacker.CurrentOverstrike <= 0)
                continue;

            // Stun impide Overstrike, pero no lo consume.
            if (attacker.IsStunned)
                continue;

            if (attack.Lane == null)
                continue;

            Transform portalPoint =
                attack.Lane.GetPortalAttackPoint(attacker.IsAlly);

            if (portalPoint == null)
                continue;

            Portals portal =
                portalPoint.GetComponentInParent<Portals>();

            if (portal == null)
                continue;

            int damage = attacker.CurrentOverstrike;
            bool impactApplied = false;

            Action onImpact = () =>
            {
                if (impactApplied)
                    return;

                impactApplied = true;
                portal.TakeDamage(damage);

                Debug.Log(
                    $"{attacker.CardData.CardName} ejecutó Overstrike " +
                    $"e infligió {damage} al portal."
                );
            };

            display.OnAttackImpact += onImpact;

            display.PlayOverstrike();

            float elapsed = 0f;

            while (!display.AttackFinished &&
                   elapsed < maxAttackWait)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            display.OnAttackImpact -= onImpact;

            if (!impactApplied)
            {
                Debug.LogWarning(
                    $"Overstrike de {attacker.CardData.CardName} " +
                    "no recibió AttackImpact."
                );
            }

            if (!display.AttackFinished)
            {
                Debug.LogWarning(
                    $"Overstrike de {attacker.CardData.CardName} " +
                    "no recibió AttackEnd."
                );
            }
        }
    }

    // ==========================================
    // DOUBLE ATTACK
    // ==========================================

    public IEnumerator ResolveDoubleAttack(
        LandLane lane,
        bool isAlly)
    {
        BattleResolver resolver =
            GameManager.Instance?.Resolver;

        if (resolver == null)
            yield break;

        // Mantener el orden: Slot 2 y luego Slot 1.
        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject root = lane.GetTroop(isAlly, slot);

            if (root == null)
                continue;

            TroopInGame troop =
                root.GetComponentInChildren<TroopInGame>();

            if (troop == null ||
                !troop.CanAttack ||
                !troop.HasPassive(AbilityPassive.DoubleAttack))
            {
                continue;
            }

            Debug.Log(
                $"DOUBLE ATTACK - {troop.CardData.CardName}"
            );

            troop.Attack();

            // Esperar el ataque y sus reacciones
            // antes de pasar a la siguiente tropa.
            yield return resolver.WaitUntilIdle();
        }
    }
}
