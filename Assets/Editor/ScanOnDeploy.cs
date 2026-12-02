using UnityEngine;
using UnityEditor;
using System.Text;

public static class OnDeployScanner
{
    [MenuItem("CardWars/Abilities/Scan OnDeploy")]
    public static void Scan()
    {
        string[] guids = AssetDatabase.FindAssets(
            "t:TroopCardData");

        StringBuilder report = new StringBuilder();

        int cardCount = 0;
        int abilityCount = 0;

        foreach (string guid in guids)
        {
            string path =
                AssetDatabase.GUIDToAssetPath(guid);

            TroopCardData card =
                AssetDatabase.LoadAssetAtPath
                <TroopCardData>(path);

            if (card == null || card.Abilities == null)
                continue;

            bool found = false;

            foreach (AbilityData ability in card.Abilities)
            {
                if (ability == null ||
                    ability.Trigger != TriggerType.OnDeploy)
                    continue;

                if (!found)
                {
                    report.AppendLine(
                        $"\n========== {card.CardName} ==========");

                    cardCount++;
                    found = true;
                }

                abilityCount++;

                report.AppendLine(
                    $"Filter: {ability.Filter}");

                report.AppendLine(
                    $"Condition: {ability.Condition}");

                report.AppendLine(
                    $"ConditionFamily: {ability.ConditionFamily}");

                report.AppendLine(
                    $"ConditionSelfInclusion: " +
                    $"{ability.ConditionSelfInclusion}");

                report.AppendLine(
                    $"ConditionLaneRadius: " +
                    $"{ability.ConditionLaneRadius}");

                report.AppendLine(
                    $"StatFilter: {ability.StatFilter}");

                report.AppendLine(
                    $"Comparison: {ability.Comparison}");

                report.AppendLine(
                    $"CompareValue: {ability.CompareValue}");

                if (ability.Effects == null)
                    continue;

                int index = 0;

                foreach (EffectData effect in ability.Effects)
                {
                    if (effect == null)
                        continue;

                    index++;

                    report.AppendLine(
                        $"\nEffect {index}: {effect.EffectType}");

                    report.AppendLine(
                        $"  Modify: {effect.Modify}");

                    report.AppendLine(
                        $"  Duration: {effect.Duration}");

                    report.AppendLine(
                        $"  Target: {effect.Target}");

                    report.AppendLine(
                        $"  TargetSelfInclusion: " +
                        $"{effect.TargetSelfInclusion}");

                    report.AppendLine(
                        $"  Scaling: {effect.ScalingType}");

                    report.AppendLine(
                        $"  LaneRadius: {effect.LaneRadius}");

                    report.AppendLine(
                        $"  FamilyTarget: {effect.FamilyTarget}");

                    report.AppendLine(
                        $"  RarityTarget: {effect.RarityTarget}");

                    report.AppendLine(
                        $"  LaneDestination: " +
                        $"{effect.LaneDestination}");

                    report.AppendLine(
                        $"  CardSelection: {effect.CardSelection}");

                    report.AppendLine(
                        $"  Value: {effect.Value}");

                    report.AppendLine(
                        $"  Quantity: {effect.Quantity}");

                    if (effect.AbilitiesToGrant != null)
                    {
                        foreach (AbilityAsset asset
                            in effect.AbilitiesToGrant)
                        {
                            if (asset != null)
                                report.AppendLine(
                                    $"  GrantAbility: {asset.name}");
                        }
                    }

                    if (effect.AbilityPasiveToGrant != null)
                    {
                        foreach (var passive
                            in effect.AbilityPasiveToGrant)
                        {
                            report.AppendLine(
                                $"  GrantPassive: {passive}");
                        }
                    }
                }
            }
        }

        report.Insert(0,
            $"ONDEPLOY REPORT\n" +
            $"Cards: {cardCount}\n" +
            $"Abilities: {abilityCount}\n");

        string result = report.ToString();

        EditorGUIUtility.systemCopyBuffer = result;

        Debug.Log(result);
    }
}