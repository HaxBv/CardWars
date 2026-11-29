using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;



public class TargetResolver
{
    public List<TroopInGame> GetValidTroops(
        SelectionSide side,
        bool sourceIsAlly)
    {
        List<TroopInGame> validTroops = new();

        BoardManager board = BoardManager.Instance;

        if (board == null)
            return validTroops;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            if (side == SelectionSide.Ally ||
                side == SelectionSide.Both)
            {
                CollectTroops(
                    lane, sourceIsAlly, validTroops);
            }

            if (side == SelectionSide.Enemy ||
                side == SelectionSide.Both)
            {
                CollectTroops(
                    lane, !sourceIsAlly, validTroops);
            }
        }

        return validTroops;
    }
    public TroopInGame ResolveSelf(TroopInGame owner)
    {
        if (owner == null || !owner.IsAlive)
            return null;

        return owner;
    }
    private void CollectTroops(
        LandLane lane,
        bool isAlly,
        List<TroopInGame> validTroops)
    {
        for (int slot = 2; slot >= 1; slot--)
        {
            GameObject root = lane.GetTroop(isAlly, slot);

            if (root == null || !root.activeInHierarchy)
                continue;

            TroopInGame troop =
                root.GetComponentInChildren<TroopInGame>();

            if (troop == null || !troop.IsAlive)
                continue;

            validTroops.Add(troop);
        }
    }
  
    public List<TroopInGame> GetMovableTroops(
    SelectionSide side,
    bool sourceIsAlly)
    {
        List<TroopInGame> candidates =
            GetValidTroops(side, sourceIsAlly);

        candidates.RemoveAll(troop => !HasValidDestination(troop));

        return candidates;
    }
    private bool HasValidDestination(TroopInGame troop)
    {
        BoardManager board = BoardManager.Instance;

        if (board == null || troop == null || !troop.IsAlive)
            return false;

        foreach (LandLane lane in board.GetOrderedLanes())
        {
            if (board.GetAutomaticSlot(troop, lane) != -1)
                return true;
        }

        return false;
    }
    public List<TroopInGame> GetAbilityTargets(
    AbilityContext context,
    EffectData effect)
    {
        List<TroopInGame> candidates = new();

        if (context == null ||
            context.Owner == null ||
            effect == null)
        {
            return candidates;
        }

        TroopInGame owner = context.Owner;

        switch (effect.Target)
        {
            case TargetType.Self:

                if (owner.IsAlive)
                    candidates.Add(owner);

                break;

            case TargetType.SelectedAlly:
            case TargetType.RandomAlly:
            case TargetType.AllAlliedUnits:

                candidates = GetValidTroops(
                    SelectionSide.Ally,
                    owner.IsAlly);

                break;

            case TargetType.SelectedEnemy:
            case TargetType.RandomEnemy:
            case TargetType.AllEnemyUnits:

                candidates = GetValidTroops(
                    SelectionSide.Enemy,
                    owner.IsAlly);

                break;

            case TargetType.AllUnits:

                candidates = GetValidTroops(
                    SelectionSide.Both,
                    owner.IsAlly);

                break;

            default:

                return candidates;
        }

        candidates.RemoveAll(troop =>
            !IsValidAbilityTarget(context, effect, troop));

        return candidates;
    }
    public bool IsValidAbilityTarget(
    AbilityContext context,
    EffectData effect,
    TroopInGame target)
    {
        if (target == null || !target.IsAlive)
            return false;

        TroopInGame owner = context.Owner;

        // SELF INCLUSION
        if (effect.TargetSelfInclusion ==
            SelfInclusion.ExcludeSelf &&
            target == owner)
        {
            return false;
        }

        // FAMILY
        if (effect.FamilyTarget != CardFamily.None &&
            !target.HasFamily(effect.FamilyTarget))
        {
            return false;
        }

        // RARITY
        if (effect.RarityTarget != CardRarity.None &&
            target.CurrentRarity != effect.RarityTarget)
        {
            return false;
        }

        // STAT FILTER
        if (!EvaluateStatFilter(context.Ability, target))
            return false;

        // MOVEMENT FILTER
        // MOVEMENT FILTER
        if (effect.EffectType == EffectType.Move)
        {
            BoardManager board = BoardManager.Instance;

            if (board == null)
                return false;

            switch (effect.LaneDestination)
            {
                case LaneDestination.OwnLane:

                    return board.GetAutomaticSlot(
                        target,
                        board.GetTroopLane(owner)) != -1;

                case LaneDestination.SelectedLane:
                case LaneDestination.RandomLane:

                    return HasValidDestination(target);

                default:

                    return false;
            }
        }

        return true;
    }
    private bool EvaluateStatFilter(
    AbilityData ability,
    TroopInGame target)
    {
        if (ability.StatFilter == StatType.None)
            return true;

        int statValue;

        switch (ability.StatFilter)
        {
            case StatType.Attack:
                statValue = target.CurrentAttack;
                break;

            case StatType.Health:
                statValue = target.CurrentHealth;
                break;

            case StatType.Armor:
                statValue = target.CurrentArmor;
                break;

            case StatType.Shield:
                statValue = target.CurrentShield;
                break;

            case StatType.ShieldArmor:
                statValue = target.CurrentShieldArmor;
                break;

            case StatType.Cost:
                statValue = target.CurrentCost;
                break;

            case StatType.Burn:
                statValue = target.CurrentBurn;
                break;

            case StatType.Overstrike:
                statValue = target.CurrentOverstrike;
                break;

            case StatType.Weight:
                statValue = target.CardInstance.CurrentWeight;
                break;

            default:
                return false;
        }

        return ability.Comparison switch
        {
            ComparisonType.None => true,

            ComparisonType.Equal =>
                statValue == ability.CompareValue,

            ComparisonType.NotEqual =>
                statValue != ability.CompareValue,

            ComparisonType.Greater =>
                statValue > ability.CompareValue,

            ComparisonType.GreaterOrEqual =>
                statValue >= ability.CompareValue,

            ComparisonType.Less =>
                statValue < ability.CompareValue,

            ComparisonType.LessOrEqual =>
                statValue <= ability.CompareValue,

            _ => false
        };
    }
    public IEnumerator SelectTroop(
     List<TroopInGame> candidates,
     Action<TroopInGame> onCompleted)
    {
        SelectionManager selection =
            SelectionManager.Instance;

        if (selection == null ||
            candidates == null ||
            candidates.Count == 0)
        {
            onCompleted?.Invoke(null);
            yield break;
        }

        TroopInGame selectedTroop = null;
        bool completed = false;

        void HandleSelected(TroopInGame troop)
        {
            if (!candidates.Contains(troop))
                return;

            selectedTroop = troop;
            completed = true;
        }

        selection.OnTroopSelected += HandleSelected;

        try
        {
            selection.BeginSelection(candidates);

            while (!completed && selection.IsSelecting)
            {
                yield return null;
            }
        }
        finally
        {
            selection.OnTroopSelected -= HandleSelected;
        }

        onCompleted?.Invoke(selectedTroop);
    }
    public IEnumerator SelectSlot(
    TroopInGame troop,
    Action<LandLane, int> onCompleted)
    {
        SelectionManager selection =
            SelectionManager.Instance;

        if (selection == null ||
            troop == null ||
            !troop.IsAlive)
        {
            onCompleted?.Invoke(null, -1);
            yield break;
        }

        LandLane selectedLane = null;
        int selectedSlot = -1;

        bool completed = false;

        void HandleSelected(LandLane lane, int slot)
        {
            selectedLane = lane;
            selectedSlot = slot;
            completed = true;
        }

        selection.OnSlotSelected += HandleSelected;

        try
        {
            if (selection.BeginSlotSelection(troop))
            {
                while (!completed &&
                       selection.IsSelecting)
                {
                    yield return null;
                }
            }
        }
        finally
        {
            selection.OnSlotSelected -= HandleSelected;
        }

        onCompleted?.Invoke(selectedLane, selectedSlot);
    }

}