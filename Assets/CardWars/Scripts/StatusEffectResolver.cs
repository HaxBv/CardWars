using System.Collections;
using UnityEngine;

public class StatusEffectResolver
{
    // ==========================================
    // POISON
    // ==========================================

    public IEnumerator ResolvePoison(TroopInGame troop)
    {
        if (troop == null || !troop.IsAlive)
            yield break;

        if (!troop.ConsumePoisonPeriod())
            yield break;

        troop.TakeDamage(1,trueDamage: true,triggersBurn: false);

        Debug.Log(
            $"POISON - {troop.CardData.CardName} " +
            $"received 1 True Damage."
        );
    }
}