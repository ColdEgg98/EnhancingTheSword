using System;
using UnityEditor;
using UnityEngine;

public static class EnhancementFailureRulesCheck
{
    [MenuItem("Tools/Validate Enhancement Failure Rules")]
    public static void Run()
    {
        CheckRarity(0, 40, 20, 40);
        CheckRarity(1, 35, 20, 45);
        CheckRarity(2, 30, 20, 50);
        CheckRarity(3, 25, 20, 55);
        CheckRarity(4, 20, 15, 65);
        CheckRarity(5, 15, 10, 75);
        CheckRarity(6, 10, 5, 85);
        Debug.Log("Enhancement failure rules passed for all 700 rolls across rarities 0–6.");
    }

    private static void CheckRarity(int rarityValue, int maintain, int downgrade, int destroy)
    {
        var rarity = (ERarity)rarityValue;
        if (!EnhancementFailureRules.Supports(rarity) || maintain + downgrade + destroy != 100)
            throw new InvalidOperationException($"Invalid failure weights for rarity {rarityValue}.");

        int roll = 0;
        CheckRange(rarity, ref roll, maintain, EnhancementFailureOutcome.Maintain);
        CheckRange(rarity, ref roll, downgrade, EnhancementFailureOutcome.Downgrade);
        CheckRange(rarity, ref roll, destroy, EnhancementFailureOutcome.Destroy);
    }

    private static void CheckRange(ERarity rarity, ref int roll, int count, EnhancementFailureOutcome expected)
    {
        for (int end = roll + count; roll < end; roll++)
        {
            var actual = EnhancementFailureRules.Resolve(rarity, roll);
            if (actual != expected)
                throw new InvalidOperationException($"{rarity}, roll {roll}: expected {expected}, got {actual}.");
        }
    }
}
