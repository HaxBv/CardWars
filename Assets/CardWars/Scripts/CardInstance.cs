
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class CardInstance
{
    public CardData CardData { get; private set; }

    public int CurrentCost { get; private set; }
    public int CurrentWeight { get; private set; }

    public CardRarity CurrentRarity { get; private set; }

    private List<CardFamily> currentFamilies = new();

    public IReadOnlyList<CardFamily> CurrentFamilies =>
        currentFamilies;

    private readonly List<AbilityData> currentAbilities = new();
    private readonly List<AbilityAsset> permanentAbilities = new();

    public IReadOnlyList<AbilityAsset> PermanentAbilities =>
        permanentAbilities;

    public IReadOnlyList<AbilityData> CurrentAbilities =>
        currentAbilities;

    public event Action<CardInstance> OnAbilitiesChanged;
    public string CurrentDescription { get; private set; }

    public string CurrentPhrase { get; private set; }
    public CardInstance(CardData data)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        CardData = data;

        CurrentCost = data.Cost;
        CurrentWeight = data.Weight;
        CurrentDescription = data.DescriptionAbility;
        CurrentPhrase = data.Phrase;

        CurrentRarity = data.Rarity;

        if (data.Family != null)
        {
            currentFamilies.AddRange(data.Family);
        }

        if (data.Abilities != null)
        {
            foreach (AbilityData ability in data.Abilities)
            {
                if (ability == null)
                    continue;

                currentAbilities.Add(ability);
            }
        }
    }

    public void ModifyCost(int amount)
    {
        CurrentCost = Mathf.Max(
            0, CurrentCost + amount);
    }

    public void ModifyWeight(int amount)
    {
        CurrentWeight = Mathf.Max(
            0, CurrentWeight + amount);
    }

    public void SetDescription(string description)
    {
        CurrentDescription = description;
    }

    public void SetPhrase(string phrase)
    {
        CurrentPhrase = phrase;
    }

    public void SetRarity(CardRarity rarity)
    {
        CurrentRarity = rarity;
    }

    public bool HasFamily(CardFamily family)
    {
        return currentFamilies.Contains(family);
    }

    public void AddFamily(CardFamily family)
    {
        if (HasFamily(family))
            return;

        currentFamilies.Add(family);
    }

    public void RemoveFamily(CardFamily family)
    {
        currentFamilies.Remove(family);
    }
    // ==========================================
    // CURRENT ABILITIES
    // ==========================================

    public bool HasAbility(AbilityData ability)
    {
        return ability != null &&
               currentAbilities.Contains(ability);
    }

    public bool AddAbility(AbilityData ability)
    {
        if (ability == null || HasAbility(ability))
            return false;

        currentAbilities.Add(ability);

        OnAbilitiesChanged?.Invoke(this);

        return true;
    }

    public bool RemoveAbility(AbilityData ability)
    {
        if (ability == null)
            return false;

        if (!currentAbilities.Remove(ability))
            return false;

        OnAbilitiesChanged?.Invoke(this);

        return true;
    }

    public void ClearAbilities()
    {
        if (currentAbilities.Count == 0)
            return;

        currentAbilities.Clear();

        OnAbilitiesChanged?.Invoke(this);
    }

    public bool GrantPermanentAbility(AbilityAsset asset)
    {
        if (asset == null || asset.ability == null)
            return false;

        // Evitar duplicar el mismo AbilityAsset.
        if (permanentAbilities.Contains(asset))
            return false;

        permanentAbilities.Add(asset);

        // Evitar duplicar la habilidad activa.
        if (!HasAbility(asset.ability))
        {
            currentAbilities.Add(asset.ability);

            OnAbilitiesChanged?.Invoke(this);
        }

        return true;
    }
    public void CopyPermanentAbilitiesFrom(CardInstance source)
    {
        if (source == null || ReferenceEquals(source, this))
            return;

        foreach (AbilityAsset asset in source.PermanentAbilities)
        {
            GrantPermanentAbility(asset);
        }
    }
}
