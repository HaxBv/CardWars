
using System;
using System.Collections;
using UnityEngine;

public class AttackExecutor
{
    private readonly CombatMovement combatMovement;
    private readonly CombatDamageResolver damageResolver;
    private readonly float maxAttackWait;

    public AttackExecutor(
        CombatMovement combatMovement,
        CombatDamageResolver damageResolver,
        float maxAttackWait)
    {
        this.combatMovement = combatMovement;
        this.damageResolver = damageResolver;
        this.maxAttackWait = maxAttackWait;
    }

    public IEnumerator ExecuteAttack(
        AttackOrder attack,
        bool isExtraAttack = false)
    {
        if (attack == null)
            yield break;

        GameObject root = attack.Root;
        TroopInGame attacker = attack.Attacker;
        TroopDisplay display = attack.Display;

        if (root == null || attacker == null || display == null)
            yield break;

        if (attacker.CardInstance == null || attack.Damage <= 0)
            yield break;

        // ==========================================
        // STUN
        // ==========================================

        if (attacker.ConsumeStun())
        {
            Debug.Log(
                $"{attacker.CardData.CardName} is stunned " +
                "and skips its next attack."
            );

            yield break;
        }

        bool isMelee = attacker.CardData.IsMelee;

        // ==========================================
        // MELEE MOVEMENT
        // ==========================================

        if (isMelee)
        {
            Vector3 attackPosition =
                combatMovement.GetMeleeAttackPosition(attack);

            yield return combatMovement.SmoothMove(
                root.transform,
                attackPosition
            );
        }

        // ==========================================
        // ATTACK IMPACT
        // ==========================================

        bool causedFrenzy = false;
        bool impactApplied = false;

        Action onImpact = () =>
        {
            if (impactApplied)
                return;

            impactApplied = true;

            causedFrenzy |=
                damageResolver.ApplyAttackImpact(attack);
        };

        display.OnAttackImpact += onImpact;

        // ==========================================
        // ATTACK ANIMATION
        // ==========================================

        if (isExtraAttack)
            display.PlayDoubleAttack();
        else
            display.PlayAttack();

        // ==========================================
        // WAIT FOR ANIMATION
        // ==========================================

        float elapsed = 0f;

        while (!display.AttackFinished &&
               elapsed < maxAttackWait)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        display.OnAttackImpact -= onImpact;

        if (!display.ImpactTriggered)
        {
            Debug.LogWarning(
                $"No se recibió AttackImpact de " +
                $"{attacker.CardData.CardName}."
            );
        }

        if (!display.AttackFinished)
        {
            Debug.LogWarning(
                $"No se recibió AttackEnd de " +
                $"{attacker.CardData.CardName}."
            );
        }

        // ==========================================
        // RETURN TO ORIGINAL POSITION
        // ==========================================

        if (isMelee && root != null)
        {
            yield return combatMovement.SmoothMove(
                root.transform,
                attack.HomePosition
            );

            if (root != null)
                root.transform.position = attack.HomePosition;
        }

        // ==========================================
        // FRENZY
        // ==========================================

        if (causedFrenzy &&
            attacker != null &&
            attacker.CanAttack)
        {
            Debug.Log(
                $"FRENZY - {attacker.CardData.CardName} " +
                "solicita un ataque adicional."
            );

            attacker.Attack();
        }
    }
}
