using System;
using UnityEngine;

internal sealed class TraitTreePresentation : MonoBehaviour
{
    // These keys identify existing catalog groups. The catalog still owns the actual requirements.
    [Serializable]
    private sealed class Stage
    {
        [SerializeField] private int threshold;
        [SerializeField] private string label;

        public int Threshold => threshold;
        public string Label => label;
    }

    [Serializable]
    private sealed class Category
    {
        [SerializeField] private string name;
        [SerializeField] private Stage[] stages = Array.Empty<Stage>();

        public string Name => name;
        public Stage[] Stages => stages;
    }

    [Serializable]
    private sealed class Placement
    {
        public string traitId;
        public float column;
    }

    [SerializeField] private Placement[] placements = Array.Empty<Placement>();
    [SerializeField] private Category[] categories = Array.Empty<Category>();

    public float Column(string traitId, float fallback)
    {
        foreach (var placement in placements)
            if (placement.traitId == traitId)
                return placement.column;
        return fallback;
    }

    public string StageName(string category, int threshold)
    {
        foreach (var entry in categories)
            if (entry.Name == category)
                foreach (var stage in entry.Stages)
                    if (stage.Threshold == threshold)
                        return stage.Label;

        return threshold == 0 ? "기초" : null;
    }
}
