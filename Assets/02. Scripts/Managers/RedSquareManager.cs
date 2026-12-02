using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class RedSquareManager
{
    public Action<RectTransform> RedSquareGenerater;
    public Action<RectTransform, float, float> ResizableRedSquareGenerater;
    public Action<RectTransform> RedSquareRemover;
    public Action RedSquareAllRemover;

    public Dictionary<RectTransform, RedSquare> activeRedSquares;
    private readonly Dictionary<RectTransform, HashSet<string>> reasons = new();

    public RedSquareManager()
    {
        activeRedSquares = new Dictionary<RectTransform, RedSquare>();
        RedSquareGenerater += target => SetReason(target, "", true);
        ResizableRedSquareGenerater += (target, size, offset) => SetReason(target, "", true, size, offset);
        RedSquareRemover += target => SetReason(target, "", false);
        RedSquareAllRemover += RemoveAllOfRedSquare;
    }


    internal void SetReason(RectTransform target, string reason, bool visible, float? size = null, float offset = 0)
    {
        if (ReferenceEquals(target, null)) return;
        if (!reasons.TryGetValue(target, out var current))
        {
            if (!visible || target == null) return;
            reasons.Add(target, current = new HashSet<string>(StringComparer.Ordinal));
        }
        if (visible) current.Add(reason);
        else current.Remove(reason);
        if (current.Count == 0)
        {
            if (activeRedSquares.Remove(target, out var existing) && existing != null) existing.Remove();
            reasons.Remove(target);
        }
        else if (target != null && !activeRedSquares.ContainsKey(target))
        {
            if (!target.TryGetComponent(out RedSquare indicator)) indicator = target.gameObject.AddComponent<RedSquare>();
            if (size.HasValue) _ = indicator.Generate(target, size.Value, offset);
            else _ = indicator.Generate(target);
            activeRedSquares.Add(target, indicator);
        }
    }

    private void RemoveAllOfRedSquare()
    {
        reasons.Clear();

        foreach (var r in activeRedSquares)
        {
            if (r.Value != null) r.Value.Remove();
        }
        activeRedSquares.Clear();
    }
}
