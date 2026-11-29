
using System.Collections;
using UnityEngine;

public class CombatMovement
{
    private readonly float moveSpeed;
    private readonly AnimationCurve movementCurve;

    public CombatMovement(
        float moveSpeed,
        AnimationCurve movementCurve)
    {
        this.moveSpeed = moveSpeed;
        this.movementCurve = movementCurve;
    }

    public IEnumerator SmoothMove(
        Transform troop,
        Vector3 destination)
    {
        if (troop == null)
            yield break;

        Vector3 startPosition = troop.position;

        float distance = Vector3.Distance(
            startPosition,
            destination
        );

        if (distance <= 0.01f)
        {
            troop.position = destination;
            yield break;
        }

        float duration = distance /
            Mathf.Max(0.01f, moveSpeed);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (troop == null)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = movementCurve.Evaluate(t);

            troop.position = Vector3.LerpUnclamped(
                startPosition,
                destination,
                smoothT
            );

            yield return null;
        }

        if (troop != null)
            troop.position = destination;
    }

    public Vector3 GetMeleeAttackPosition(
        AttackOrder attack)
    {
        Vector3 origin = attack.HomePosition;

        float direction =
            attack.Attacker.IsAlly ? 1f : -1f;

        float attackSpacing =
            attack.Attacker.CardData.AttackSpacing;

        float targetX;

        if (attack.Target != null)
        {
            Transform targetRoot =
                attack.Target.transform.parent;

            targetX = targetRoot != null
                ? targetRoot.position.x
                : attack.Target.transform.position.x;
        }
        else if (attack.PortalAttackPoint != null)
        {
            targetX = attack.PortalAttackPoint.position.x;
        }
        else
        {
            Debug.LogWarning(
                $"No se encontró punto de ataque al portal " +
                $"para {attack.Attacker.CardData.CardName}"
            );

            return origin;
        }

        float desiredX =
            targetX - direction * attackSpacing;

        float travelDistance = Mathf.Max(
            0f,
            (desiredX - origin.x) * direction
        );

        return origin +
            Vector3.right * direction * travelDistance;
    }
}
