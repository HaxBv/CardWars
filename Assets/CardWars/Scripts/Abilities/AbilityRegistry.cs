using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public sealed class RegisteredAbility
{
    public TroopInGame Owner { get; }

    public CardInstance OwnerInstance { get; }

    public AbilityData Ability { get; }

    public TriggerType Trigger => Ability.Trigger;

    public RegisteredAbility(
        TroopInGame owner,
        CardInstance ownerInstance,
        AbilityData ability)
    {
        Owner = owner;
        OwnerInstance = ownerInstance;
        Ability = ability;
    }
}
public sealed class TriggerContext
{
    public TriggerType Trigger { get; }

    // Participante principal del evento.
    public TroopInGame EventTroop { get; }

    public CardInstance EventCard { get; }

    // Participantes del combate.
    public TroopInGame Attacker { get; }

    public TroopInGame Victim { get; }

    // Información del evento.
    public int Damage { get; }

    public int OriginLaneID { get; }

    public int DestinationLaneID { get; }

    public bool? EventIsAlly { get; }

    public TriggerContext(
        TriggerType trigger,
        TroopInGame eventTroop = null,
        CardInstance eventCard = null,
        TroopInGame attacker = null,
        TroopInGame victim = null,
        int damage = 0,
        int originLaneID = -1,
        int destinationLaneID = -1,
        bool? eventIsAlly = null)
    {
        Trigger = trigger;

        EventTroop = eventTroop;
        EventCard = eventCard ?? eventTroop?.CardInstance;

        Attacker = attacker;
        Victim = victim;

        Damage = damage;

        OriginLaneID = originLaneID;
        DestinationLaneID = destinationLaneID;

        EventIsAlly = eventIsAlly ?? eventTroop?.IsAlly;
    }
}
public sealed class AbilityContext
{
    public RegisteredAbility Registration { get; }

    public TriggerContext Event { get; }

    public TroopInGame Owner =>
        Registration.Owner;

    public CardInstance OwnerInstance =>
        Registration.OwnerInstance;

    public AbilityData Ability =>
        Registration.Ability;

    public TriggerType Trigger =>
        Event.Trigger;

    public bool OwnerIsAlly { get; }

    public bool IsOwnerInstanceValid =>
        Owner != null &&
        ReferenceEquals(
            Owner.CardInstance,
            OwnerInstance
        );

    public AbilityContext(
        RegisteredAbility registration,
        TriggerContext triggerContext)
    {
        Registration = registration;

        Event = triggerContext;

        OwnerIsAlly = registration.Owner.IsAlly;
    }
}

public sealed class TriggerDispatcher
{
    private readonly AbilityRegistry registry;

    public TriggerDispatcher(AbilityRegistry registry)
    {
        this.registry = registry;
    }

    public List<AbilityContext> CollectAbilities(
        TriggerContext context)
    {
        List<AbilityContext> result = new();

        if (context == null)
            return result;

        switch (context.Trigger)
        {
            // Triggers individuales.
            case TriggerType.OnDeploy:
            case TriggerType.OnHit:
            case TriggerType.OnPortalHit:
            case TriggerType.OnDamaged:
            case TriggerType.OnKill:
            case TriggerType.OnDeath:
            case TriggerType.OnLaneChanged:

                CollectIndividual(context, result);
                break;

            // Triggers globales.
            case TriggerType.OnUnitSummoned:
            case TriggerType.OnUnitDeath:

            case TriggerType.StartRound:
            case TriggerType.EndRound:

            case TriggerType.StartPhase1:
            case TriggerType.EndPhase1:

            case TriggerType.StartPhase2:
            case TriggerType.EndPhase2:

            case TriggerType.StartPhase3:
            case TriggerType.EndPhase3:

            case TriggerType.StartPeriod:
            case TriggerType.EndPeriod:

            case TriggerType.StartDay:
            case TriggerType.EndDay:

            case TriggerType.StartNight:
            case TriggerType.EndNight:

                CollectGlobal(context, result);
                break;
        }

        return result;
    }

    private void CollectIndividual(
        TriggerContext context,
        List<AbilityContext> result)
    {
        TroopInGame owner = context.EventTroop;

        if (owner == null)
            return;

        var abilities = registry.GetAbilities(
            owner,
            context.Trigger
        );

        foreach (AbilityData ability in abilities)
        {
            RegisteredAbility registration = new(
                owner,
                owner.CardInstance,
                ability
            );

            result.Add(
                new AbilityContext(registration, context)
            );
        }
    }

    private void CollectGlobal(
        TriggerContext context,
        List<AbilityContext> result)
    {
        var abilities = registry.GetAbilities(
            context.Trigger
        );

        foreach (RegisteredAbility registration in abilities)
        {
            if (registration.Owner == null ||
                !registration.Owner.IsAlive)
            {
                continue;
            }

            result.Add(
                new AbilityContext(registration, context)
            );
        }
    }
}

public sealed class FilterResolver
{
    public bool Evaluate(AbilityContext context)
    {
        if (context == null ||
            !context.IsOwnerInstanceValid)
        {
            return false;
        }

        AbilityData ability = context.Ability;

        TriggerContext trigger = context.Event;

        TroopInGame eventTroop = trigger.EventTroop;

        bool isSelf =
            ReferenceEquals(
                trigger.EventCard,
                context.OwnerInstance
            );

        bool hasUnit = eventTroop != null &&
                       trigger.EventCard != null;

        bool isAlly = trigger.EventIsAlly.HasValue &&
                      trigger.EventIsAlly.Value ==
                      context.OwnerIsAlly;

        bool isEnemy = trigger.EventIsAlly.HasValue &&
                       trigger.EventIsAlly.Value !=
                       context.OwnerIsAlly;

        switch (ability.Filter)
        {
            case FilterType.None:
                return true;

            case FilterType.Self:
                return isSelf ||
                       IsTemporalTrigger(trigger.Trigger);

            case FilterType.NotSelf:
                return hasUnit && !isSelf;

            case FilterType.AllyUnit:
                return hasUnit && isAlly;

            case FilterType.EnemyUnit:
                return hasUnit && isEnemy;

            case FilterType.SummonedFamily:
                return trigger.Trigger ==
                       TriggerType.OnUnitSummoned &&
                       hasUnit &&
                       MatchesFamily(context);

            case FilterType.AllyFamily:
                return hasUnit &&
                       isAlly &&
                       MatchesFamily(context);

            case FilterType.EnemyFamily:
                return hasUnit &&
                       isEnemy &&
                       MatchesFamily(context);


            default:
                return false;
        }
    }

    private bool MatchesFamily(AbilityContext context)
    {
        CardInstance eventCard = context.Event.EventCard;

        if (eventCard == null)
            return false;

        return eventCard.HasFamily(
            context.Ability.ConditionFamily
        );
    }

    private bool IsTemporalTrigger(TriggerType trigger)
    {
        switch (trigger)
        {
            case TriggerType.StartRound:
            case TriggerType.EndRound:

            case TriggerType.StartPhase1:
            case TriggerType.EndPhase1:

            case TriggerType.StartPhase2:
            case TriggerType.EndPhase2:

            case TriggerType.StartPhase3:
            case TriggerType.EndPhase3:

            case TriggerType.StartPeriod:
            case TriggerType.EndPeriod:

            case TriggerType.StartDay:
            case TriggerType.EndDay:

            case TriggerType.StartNight:
            case TriggerType.EndNight:

            case TriggerType.StartCombatInThisLane:
            case TriggerType.EndCombatInThisLane:
                return true;

            default:
                return false;
        }
    }
}
public sealed class ConditionResolver
{
    public bool Evaluate(AbilityContext context)
    {
        if (context == null ||
            !context.IsOwnerInstanceValid)
        {
            return false;
        }

        TroopInGame owner = context.Owner;
        AbilityData ability = context.Ability;

        switch (ability.Condition)
        {
            case ConditionType.None:
                return true;

            case ConditionType.Damaged:
                return owner.CurrentHealth < owner.MaxHealth;

            case ConditionType.HasArmor:
                return EvaluateValue(
                    owner.CurrentArmor,
                    ability
                );

            case ConditionType.HasShield:
                return EvaluateValue(
                    owner.CurrentShield,
                    ability
                ); 

            case ConditionType.IsOnHeights:
                return IsOnTerrain(owner, LaneTerrain.Highground);

            case ConditionType.IsOnLands:
                return IsOnTerrain(owner, LaneTerrain.Land);

            case ConditionType.IsOnWater:
                return IsOnTerrain(owner, LaneTerrain.Aquatic);


            case ConditionType.AlliesInLane:
                return EvaluateLaneCount(context, true);

            case ConditionType.EnemiesInLane:
                return EvaluateLaneCount(context, false);

            default:
                UnityEngine.Debug.LogWarning(
                    $"CONDITION NOT IMPLEMENTED - " +
                    $"{ability.Condition}"
                );

                return false;
        }
    }

    private bool EvaluateValue(
        int currentValue,
        AbilityData ability)
    {
        if (ability.Comparison == ComparisonType.None)
            return currentValue > 0;

        return Compare(
            currentValue,
            ability.Comparison,
            ability.CompareValue
        );
    }

    private bool Compare(
        int currentValue,
        ComparisonType comparison,
        int requiredValue)
    {
        switch (comparison)
        {
            case ComparisonType.Equal:
                return currentValue == requiredValue;

            case ComparisonType.NotEqual:
                return currentValue != requiredValue;

            case ComparisonType.Greater:
                return currentValue > requiredValue;

            case ComparisonType.GreaterOrEqual:
                return currentValue >= requiredValue;

            case ComparisonType.Less:
                return currentValue < requiredValue;

            case ComparisonType.LessOrEqual:
                return currentValue <= requiredValue;

            default:
                return false;
        }
    }
    private LandLane GetOwnerLane(TroopInGame owner)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null || owner == null)
            return null;

        if (!board.TryGetTroopLocation(
            owner,
            out _,
            out int laneID,
            out _))
        {
            return null;
        }

        return board.GetLane(laneID);
    }

    private bool IsOnTerrain(
        TroopInGame owner,
        LaneTerrain terrain)
    {
        LandLane lane = GetOwnerLane(owner);

        return lane != null && lane.Terrain == terrain;
    }
    private bool EvaluateLaneCount(
     AbilityContext context,
     bool countAllies)
    {
        TroopInGame owner = context.Owner;
        AbilityData ability = context.Ability;

        BoardManager board = BoardManager.Instance;
        LandLane ownerLane = GetOwnerLane(owner);

        if (board == null || ownerLane == null)
            return false;

        bool targetSide = countAllies
            ? owner.IsAlly
            : !owner.IsAlly;

        bool includeSelf =
            ability.ConditionSelfInclusion ==
            SelfInclusion.IncludeSelf;

        int radius = UnityEngine.Mathf.Clamp(
            ability.ConditionLaneRadius, 0, 7);

        int minLane = UnityEngine.Mathf.Max(
            1, ownerLane.LaneID - radius);

        int maxLane = UnityEngine.Mathf.Min(
            8, ownerLane.LaneID + radius);

        int count = 0;

        for (int laneID = minLane; laneID <= maxLane; laneID++)
        {
            LandLane lane = board.GetLane(laneID);

            if (lane == null)
                continue;

            for (int slot = 1; slot <= 2; slot++)
            {
                UnityEngine.GameObject root =
                    lane.GetTroop(targetSide, slot);

                if (root == null)
                    continue;

                TroopInGame troop =
                    root.GetComponentInChildren<TroopInGame>();

                if (troop == null || !troop.IsAlive)
                    continue;

                if (troop == owner && !includeSelf)
                    continue;

                if (ability.ConditionFamily != CardFamily.None &&
                    !troop.HasFamily(ability.ConditionFamily))
                    continue;

                count++;
            }
        }

        return EvaluateValue(count, ability);
    }
}


public sealed class CardSelectionResolver
{
    public TroopCardData GetRandomTroop(
        CardFamily family = CardFamily.None,
        CardRarity rarity = CardRarity.None,
        TroopCardData excludedCard = null)
    {
        CardDataBase database =
            GameManager.Instance?.Database;

        if (database == null ||
            database.TroopCardByID == null)
        {
            return null;
        }

        TroopCardData selectedCard = null;
        int validCount = 0;

        foreach (TroopCardData card
            in database.TroopCardByID.Values)
        {
            if (card == null || card == excludedCard)
                continue;

            if (rarity != CardRarity.None &&
                card.Rarity != rarity)
                continue;

            if (family != CardFamily.None &&
                (card.Family == null ||
                 !card.Family.Contains(family)))
                continue;

            validCount++;

            if (Random.Range(0, validCount) == 0)
            {
                selectedCard = card;
            }
        }

        return selectedCard;
    }
}


public sealed class TransformationResolver
{
    private readonly CardSelectionResolver
        cardSelectionResolver = new();

    public bool Resolve(
        TroopInGame target,
        EffectData effect)
    {
        if (target == null ||
            !target.IsAlive ||
            effect == null)
        {
            return false;
        }

        TroopCardData selectedCard;

        switch (effect.CardSelection)
        {
            case CardSelectionType.Random:

                selectedCard =
                    cardSelectionResolver.GetRandomTroop(
                        effect.FamilyTarget,
                        effect.RarityTarget,
                        target.CardData
                    );

                break;

            default:

                Debug.LogWarning(
                    $"TRANSFORM: CardSelection " +
                    $"{effect.CardSelection} not supported."
                );

                return false;
        }

        if (selectedCard == null)
            return false;

        return target.TransformInto(selectedCard);
    }
}


public sealed class EffectResolver
{
    private readonly TransformationResolver
        transformationResolver = new();

    public bool Resolve(
       TroopInGame target,
       EffectData effect,
       TroopInGame source = null,
       LandLane selectedLane = null,
       int selectedSlot = -1)
    {
        if (target == null ||
            !target.IsAlive ||
            effect == null)
        {
            return false;
        }

        switch (effect.EffectType)
        {
            case EffectType.Transform:

                return transformationResolver.Resolve(
                    target, effect);

            case EffectType.GrantAbility:

                return GrantAbility(target, effect);

            case EffectType.ModifyAttack:
            case EffectType.ModifyHealth:
            case EffectType.ModifyArmor:
            case EffectType.ModifyShield:
            case EffectType.ModifyShieldArmor:
            case EffectType.ModifyBurn:
            case EffectType.ModifyOverstrike:

                return ModifyStat(target, effect);

            case EffectType.Heal:

                target.Heal(effect.Value);
                return true;

            case EffectType.Destroy:

                target.DestroyTroop(source);

                return true;

            case EffectType.Move:
                return Move(
                    target,
                    effect,
                    source,
                    selectedLane,
                    selectedSlot);
            default:

                Debug.LogWarning(
                    $"EFFECT NOT IMPLEMENTED - " +
                    $"{effect.EffectType}"
                );

                return false;
        }

    }

    // ==========================================
    // MOVE
    // ==========================================
    private bool Move(
    TroopInGame target,
    EffectData effect,
    TroopInGame source,
    LandLane selectedLane,
    int selectedSlot)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null ||
            source == null ||
            target == null)
        {
            return false;
        }

        LandLane destination;
        int slot;

        switch (effect.LaneDestination)
        {
            case LaneDestination.OwnLane:
                {
                    destination = board.GetTroopLane(source);

                    slot = board.GetAutomaticSlot(
                        target, destination);

                    break;
                }

            case LaneDestination.RandomLane:
                {
                    List<LandLane> validLanes = new();

                    foreach (LandLane lane in board.GetOrderedLanes())
                    {
                        if (board.GetAutomaticSlot(target, lane) != -1)
                        {
                            validLanes.Add(lane);
                        }
                    }

                    if (validLanes.Count == 0)
                        return false;

                    destination = validLanes[
                        UnityEngine.Random.Range(0, validLanes.Count)];

                    slot = board.GetAutomaticSlot(
                        target, destination);

                    break;
                }

            case LaneDestination.SelectedLane:
                {
                    destination = selectedLane;
                    slot = selectedSlot;

                    break;
                }

            default:
                return false;
        }

        if (destination == null || slot == -1)
            return false;

        return board.MoveTroop(
            target,
            destination,
            slot);
    }
    // ==========================================
    // GRANT ABILITY
    // ==========================================

    private bool GrantAbility(
        TroopInGame target,
        EffectData effect)
    {
        if (effect.AbilitiesToGrant == null)
            return false;

        if (effect.Duration != EffectDuration.Permanent)
            return false;

        bool success = false;

        foreach (AbilityAsset asset
            in effect.AbilitiesToGrant)
        {
            if (asset == null || asset.ability == null)
                continue;

            target.CardInstance.GrantPermanentAbility(asset);

            success = true;
        }

        return success;
    }

    // ==========================================
    // MODIFY STATS
    // ==========================================

    private bool ModifyStat(
        TroopInGame target,
        EffectData effect)
    {
        if (effect.Duration != EffectDuration.WhileInPlay)
            return false;

        return target.ModifyStat(
            effect.EffectType,
            effect.Modify,
            effect.Value
        );
    }
}
public sealed class AbilityExecutor
{
    private readonly TargetResolver
        targetResolver = new();

    private readonly EffectResolver
        effectResolver = new();

    public IEnumerator Execute(AbilityContext context)
    {
        if (context == null ||
            !context.IsOwnerInstanceValid)
        {
            yield break;
        }

        TroopInGame owner = context.Owner;

        CardInstance expectedInstance =
            owner.CardInstance;

        AbilityData ability = context.Ability;

        if (ability.Effects == null)
            yield break;

        // Selecciones realizadas durante esta habilidad.
        Dictionary<TargetType, TroopInGame>
            selectedTargets = new();

        Debug.Log(
            $"ABILITY START - {owner.CardData.CardName} | " +
            $"{ability.Trigger}"
        );

        foreach (EffectData effect in ability.Effects)
        {
            if (owner == null ||
                !owner.IsAlive ||
                !ReferenceEquals(
                    owner.CardInstance,
                    expectedInstance))
            {
                yield break;
            }

            if (effect == null)
                continue;

            List<TroopInGame> targets = new();

            // ======================================
            // RESOLVE TARGETS
            // ======================================

            switch (effect.Target)
            {
                case TargetType.Self:
                    {
                        targets = targetResolver.GetAbilityTargets(
                            context, effect);

                        break;
                    }

                case TargetType.SelectedAlly:
                case TargetType.SelectedEnemy:
                    {
                        List<TroopInGame> candidates =
                            targetResolver.GetAbilityTargets(
                                context, effect);

                        // Reutilizar una selección anterior.
                        if (selectedTargets.TryGetValue(
                            effect.Target,
                            out TroopInGame previousTarget))
                        {
                            if (previousTarget != null &&
                                candidates.Contains(previousTarget))
                            {
                                targets.Add(previousTarget);
                            }

                            break;
                        }

                        if (candidates.Count == 0)
                            break;

                        TroopInGame selected = null;

                        yield return targetResolver.SelectTroop(
                            candidates,
                            troop => selected = troop
                        );

                        // Comprobar nuevamente al propietario.
                        if (owner == null ||
                            !owner.IsAlive ||
                            !ReferenceEquals(
                                owner.CardInstance,
                                expectedInstance))
                        {
                            yield break;
                        }

                        selectedTargets[effect.Target] = selected;

                        if (selected != null &&
                            targetResolver.GetAbilityTargets(
                                context, effect).Contains(selected))
                        {
                            targets.Add(selected);
                        }

                        break;
                    }

                case TargetType.RandomAlly:
                case TargetType.RandomEnemy:
                    {
                        List<TroopInGame> candidates =
                            targetResolver.GetAbilityTargets(
                                context, effect);

                        if (candidates.Count > 0)
                        {
                            int index = UnityEngine.Random.Range(
                                0, candidates.Count);

                            targets.Add(candidates[index]);
                        }

                        break;
                    }

                case TargetType.AllAlliedUnits:
                case TargetType.AllEnemyUnits:
                case TargetType.AllUnits:
                    {
                        targets = targetResolver.GetAbilityTargets(
                            context, effect);

                        break;
                    }

                default:

                    Debug.LogWarning(
                        $"TARGET NOT IMPLEMENTED - " +
                        $"{effect.Target}"
                    );

                    continue;
            }

            // ======================================
            // APPLY EFFECTS
            // ======================================

            foreach (TroopInGame target in targets)
            {
                if (target == null || !target.IsAlive)
                    continue;

                LandLane selectedLane = null;
                int selectedSlot = -1;

                // Selección manual del destino.
                if (effect.EffectType == EffectType.Move &&
                    effect.LaneDestination == LaneDestination.SelectedLane)
                {
                    CardInstance expectedTargetInstance =
                        target.CardInstance;

                    yield return targetResolver.SelectSlot(
                        target,
                        (lane, slot) =>
                        {
                            selectedLane = lane;
                            selectedSlot = slot;
                        });

                    // Verificar que el propietario siga siendo válido.
                    if (owner == null ||
                        !owner.IsAlive ||
                        !ReferenceEquals(
                            owner.CardInstance, expectedInstance))
                    {
                        yield break;
                    }

                    // Verificar que el objetivo siga siendo válido.
                    if (target == null ||
                        !target.IsAlive ||
                        !ReferenceEquals(
                            target.CardInstance, expectedTargetInstance))
                    {
                        continue;
                    }

                    // Selección cancelada.
                    if (selectedLane == null || selectedSlot == -1)
                        continue;

                    if (!targetResolver.IsValidAbilityTarget(
                        context, effect, target))
                    {
                        continue;
                    }
                }

                bool success = effectResolver.Resolve(
                    target,
                    effect,
                    owner,
                    selectedLane,
                    selectedSlot);

                if (success &&
                    effect.EffectType == EffectType.Transform &&
                    target == owner)
                {
                    expectedInstance = owner.CardInstance;
                }

                Debug.Log(
                    $"EFFECT - {effect.EffectType} | " +
                    $"Target: {target.CardData.CardName} | " +
                    $"Success: {success}");
            }
        }

        Debug.Log(
            $"ABILITY FINISHED - {owner.CardData.CardName}"
        );
    }
}
public class AbilityRegistry
{
    // Propietarios registrados.
    private readonly Dictionary<TroopInGame, CardInstance>
        registeredTroops = new();

    // Habilidades agrupadas por propietario.
    private readonly Dictionary<TroopInGame, List<RegisteredAbility>>
        abilitiesByOwner = new();

    // Habilidades agrupadas por trigger.
    private readonly Dictionary<TriggerType, List<RegisteredAbility>>
        abilitiesByTrigger = new();

    public int RegisteredTroopCount =>
        registeredTroops.Count;

    // ==========================================
    // REGISTRATION
    // ==========================================

    public bool RegisterTroop(TroopInGame troop)
    {
        if (troop == null || troop.CardInstance == null)
            return false;

        // Limpiar cualquier registro anterior.
        UnregisterTroop(troop);

        CardInstance instance = troop.CardInstance;

        registeredTroops.Add(troop, instance);

        instance.OnAbilitiesChanged += HandleAbilitiesChanged;

        IndexAbilities(troop, instance);

        Debug.Log(
            $"ABILITY REGISTER - {troop.CardData.CardName} | " +
            $"Abilities: {instance.CurrentAbilities.Count}"
        );

        return true;
    }

    public bool UnregisterTroop(TroopInGame troop)
    {
        if (ReferenceEquals(troop, null))
            return false;

        if (!registeredTroops.TryGetValue(
            troop, out CardInstance instance))
        {
            return false;
        }

        instance.OnAbilitiesChanged -= HandleAbilitiesChanged;

        RemoveIndexedAbilities(troop);

        registeredTroops.Remove(troop);

        return true;
    }

    public bool IsRegistered(TroopInGame troop)
    {
        return troop != null &&
               registeredTroops.TryGetValue(
                   troop, out CardInstance instance) &&
               ReferenceEquals(instance, troop.CardInstance);
    }

    // ==========================================
    // INDEXING
    // ==========================================

    private void IndexAbilities(
        TroopInGame troop,
        CardInstance instance)
    {
        List<RegisteredAbility> ownerAbilities = new();

        abilitiesByOwner[troop] = ownerAbilities;

        foreach (AbilityData ability in instance.CurrentAbilities)
        {
            if (ability == null ||
                ability.Trigger == TriggerType.None)
            {
                continue;
            }

            RegisteredAbility registered = new(
                troop,
                instance,
                ability
            );

            ownerAbilities.Add(registered);

            if (!abilitiesByTrigger.TryGetValue(
                ability.Trigger,
                out List<RegisteredAbility> triggerAbilities))
            {
                triggerAbilities = new();

                abilitiesByTrigger.Add(
                    ability.Trigger,
                    triggerAbilities
                );
            }

            triggerAbilities.Add(registered);
        }
    }

    private void RemoveIndexedAbilities(TroopInGame troop)
    {
        if (!abilitiesByOwner.TryGetValue(
            troop, out List<RegisteredAbility> ownerAbilities))
        {
            return;
        }

        foreach (RegisteredAbility registered in ownerAbilities)
        {
            if (!abilitiesByTrigger.TryGetValue(
                registered.Trigger,
                out List<RegisteredAbility> triggerAbilities))
            {
                continue;
            }

            triggerAbilities.Remove(registered);

            if (triggerAbilities.Count == 0)
            {
                abilitiesByTrigger.Remove(registered.Trigger);
            }
        }

        abilitiesByOwner.Remove(troop);
    }

    // ==========================================
    // DYNAMIC ABILITIES
    // ==========================================

    private void HandleAbilitiesChanged(CardInstance instance)
    {
        TroopInGame owner = null;

        foreach (var entry in registeredTroops)
        {
            if (!ReferenceEquals(entry.Value, instance))
                continue;

            owner = entry.Key;
            break;
        }

        if (!IsRegistered(owner))
            return;

        RemoveIndexedAbilities(owner);

        IndexAbilities(owner, instance);

        Debug.Log(
            $"ABILITY UPDATED - {owner.CardData.CardName}"
        );
    }

    // ==========================================
    // INDIVIDUAL QUERY
    // ==========================================

    public List<AbilityData> GetAbilities(
        TroopInGame troop,
        TriggerType trigger)
    {
        List<AbilityData> result = new();

        if (!IsRegistered(troop))
            return result;

        if (!abilitiesByOwner.TryGetValue(
            troop, out List<RegisteredAbility> abilities))
        {
            return result;
        }

        foreach (RegisteredAbility registered in abilities)
        {
            if (registered.Trigger == trigger)
            {
                result.Add(registered.Ability);
            }
        }

        return result;
    }

    // ==========================================
    // GLOBAL QUERY
    // ==========================================

    public List<RegisteredAbility> GetAbilities(
        TriggerType trigger)
    {
        List<RegisteredAbility> result = new();

        if (!abilitiesByTrigger.TryGetValue(
            trigger, out List<RegisteredAbility> abilities))
        {
            return result;
        }

        foreach (RegisteredAbility registered in abilities)
        {
            if (!IsRegistered(registered.Owner))
                continue;

            if (!ReferenceEquals(
                registered.OwnerInstance,
                registered.Owner.CardInstance))
            {
                continue;
            }

            result.Add(registered);
        }

        return result;
    }

    // ==========================================
    // CLEANUP
    // ==========================================

    public void Clear()
    {
        foreach (CardInstance instance in registeredTroops.Values)
        {
            instance.OnAbilitiesChanged -= HandleAbilitiesChanged;
        }

        registeredTroops.Clear();

        abilitiesByOwner.Clear();

        abilitiesByTrigger.Clear();
    }
}