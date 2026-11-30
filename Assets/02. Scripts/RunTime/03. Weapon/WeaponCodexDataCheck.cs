#if UNITY_EDITOR
using System;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WeaponCodexDataCheck
{
    [MenuItem("Tools/Validate Weapon Codex Data")]
    public static void Run()
    {
        var weapons = Resources.Load<TextAsset>("Data/WeaponsData");
        var settings = Resources.Load<TextAsset>("Data/WeaponCollectionConfig");
        if (weapons == null || settings == null) throw new InvalidOperationException("무기 도감 원본 데이터가 없습니다.");
        Validate(JsonConvert.DeserializeObject<DataWrapper<Weapon>>(weapons.text).items, settings.text);
        if (Application.isBatchMode) ValidateMainScene();
    }

    public static void Validate(System.Collections.Generic.IEnumerable<Weapon> weapons, string settings)
    {
        var catalog = new WeaponCodexCatalog(weapons);
        var config = WeaponCollectionConfig.Parse(settings);
        var general = catalog.Ordered.Where(entry => !entry.Hidden).ToArray();
        int maxScore = general.Sum(entry => config.Score(entry.Rarity));
        string distribution = string.Join(", ", general.GroupBy(entry => entry.Rarity)
            .Select(group => $"{group.Key}={group.Count()}"));
        Debug.Log($"무기 도감 - 일반 {general.Length}종 ({distribution}), 최대 {maxScore}점, 총 지급 {config.Milestones.Sum(m => m.TraitPoints)} PT.");
        foreach (var milestone in config.Milestones)
        {
            string row = $"도감 마일스톤 {milestone.Id} / {milestone.RequiredScore}점 / {milestone.TraitPoints} PT";
            if (milestone.RequiredScore > maxScore) Debug.LogWarning($"{row} (현재 데이터에서 도달 불가)");
            else Debug.Log(row);
        }
        var missingDetails = catalog.Ordered.Where(entry =>
            string.IsNullOrWhiteSpace(entry.Weapon.Description) || !entry.Weapon.HasCodexPrice)
            .Select(entry => entry.Id).ToArray();
        if (missingDetails.Length > 0)
            Debug.LogWarning($"무기 도감 설명 또는 가격 누락 ID: {string.Join(", ", missingDetails)}");
        if (catalog.Ordered.Any(entry => !float.IsFinite(entry.Weapon.Probability)))
            throw new InvalidOperationException("유효하지 않은 무기 강화 확률이 있습니다.");

    }

    private static void ValidateMainScene()
    {
        var scene = EditorSceneManager.OpenScene("Assets/01. Scenes/MainScene.unity");
        var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CodexScreen>(true)).Single();
        var serialized = new SerializedObject(host);
        var prefab = serialized.FindProperty("screenPrefab").objectReferenceValue as RectTransform;
        var entry = serialized.FindProperty("entry").objectReferenceValue as UnityEngine.UI.Button;
        if (prefab == null || prefab.Find("Safe Area") == null ||
            entry == null || entry.transform.parent.name != "GoAchieve" ||
            serialized.FindProperty("font").objectReferenceValue == null)
            throw new InvalidOperationException("메인 씬 무기 도감 연결이 누락되었습니다.");
        Debug.Log("무기 도감 메인 씬과 프리팹 연결 확인.");
    }
}
#endif
