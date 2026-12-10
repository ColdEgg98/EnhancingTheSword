using System;
using TMPro;
using UnityEngine;

internal sealed class AchievementCodexSkin : MonoBehaviour
{
    [Serializable]
    internal struct IconReference
    {
        [SerializeField] internal string id;
        [SerializeField] internal Sprite sprite;
    }

    [SerializeField] internal Sprite background, headerDecoration, titleBanner, summaryPanel, trophy;
    [SerializeField] internal Sprite selectedTab, unselectedTab, listFrame;
    [SerializeField] internal Sprite hidden, progressTrack, progressFill, gold, fallback;
    [SerializeField] internal TMP_FontAsset bold, semiBold, medium, description, date;
    [SerializeField] internal Material grayscale;
    [SerializeField] internal AchievementCodexCard cardPrefab;
    [SerializeField] internal IconReference[] icons;

    internal Sprite Icon(string id)
    {
        foreach (var reference in icons)
            if (reference.id == id) return reference.sprite;
        return fallback;
    }
}
