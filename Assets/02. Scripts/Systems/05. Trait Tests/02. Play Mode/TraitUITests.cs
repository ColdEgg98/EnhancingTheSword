#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class TraitUITests : TraitGameFixture
{
    [UnityTest]
    public IEnumerator FirstPointUnlocksEntryAndDraftSurvivesDetailDismissal()
    {
        var canvas = new GameObject("Trait test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            var host = canvas.AddComponent(Type("TraitScreen"));
            var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/04. Trait UI/TraitScreen.prefab");
            var nodePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/04. Trait UI/TraitNode.prefab");
            Assert.That(screenPrefab, Is.Not.Null);
            Assert.That(nodePrefab, Is.Not.Null);
            SetField(host, "screenPrefab", screenPrefab.GetComponent<RectTransform>());
            SetField(host, "nodePrefab", nodePrefab.GetComponent(Type("TraitNodeView")));
            string path = AssetDatabase.GUIDToAssetPath("49e186a941c41234f9f5a0b3fbefcb8b");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            SetField(host, "font", font);

            var goTrait = new GameObject("GoTrait", typeof(RectTransform));
            goTrait.transform.SetParent(canvas.transform, false);
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(Button));
            icon.transform.SetParent(goTrait.transform, false);
            var entry = icon.GetComponent<Button>();
            entry.interactable = false;
            entry.onClick.AddListener(() => Call(host, "Open"));
            var label = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(goTrait.transform, false);
            label.font = font;
            SetField(host, "entry", entry);
            SetField(host, "entryLabel", label);

            Assert.That(LoadSlot(), Is.True);
            yield return null;
            var click = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            var badge = (RectTransform)Field(host, "entryBadge");
            var badgeCount = (TextMeshProUGUI)Field(host, "entryBadgeCount");
            Assert.That(entry.interactable, Is.False);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.parent, Is.EqualTo(icon.transform));
            Assert.That(badge.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(badge.gameObject.activeSelf, Is.False);
            entry.OnPointerClick(click);
            Assert.That(Field(host, "screen"), Is.Null);
            Assert.That(canvas.transform.Find("Trait entry placement"), Is.Null);

            Assert.That(Call(Service, "QueueAward", Achievement("no points", 0)), Is.EqualTo(0));
            Assert.That(entry.interactable, Is.False);

            var data = Field(Game, "currentData");
            SetField(Field(data, "previewData"), "isUsed", true);
            ((IList)Field(data, "myAchievementRefs")).Add("fund");
            Assert.That(Call(Service, "QueueAward", Achievement("fund", 1)), Is.EqualTo(1));
            ReplaceSaveWriter((_, _) => throw new IOException("triggered"));
            LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
            Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(false));
            Assert.That(entry.interactable, Is.False);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.False);

            ReplaceSaveWriter(Write);
            Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(true));
            Assert.That(entry.interactable, Is.True);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(badgeCount.text, Is.EqualTo("1"));
            Assert.That(LoadSlot(1), Is.True);
            Assert.That(entry.interactable, Is.False);
            Assert.That(badge.gameObject.activeSelf, Is.False);
            Assert.That(LoadSlot(), Is.True);
            Assert.That(entry.interactable, Is.True);
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(badgeCount.text, Is.EqualTo("1"));
            entry.OnPointerClick(click);
            Assert.That(((RectTransform)Field(host, "screen")).gameObject.activeSelf, Is.True);

            var firstNode = canvas.GetComponentsInChildren<Button>(true).Single(button =>
                button.transform.parent.name == "Trait precision");
            firstNode.onClick.Invoke();
            Assert.That(((RectTransform)Field(host, "details")).gameObject.activeSelf, Is.True);
            firstNode.onClick.Invoke();
            Assert.That(Progress.Spent, Is.Zero);
            Assert.That(badgeCount.text, Is.EqualTo("1"));

            var drag = ((Component)Field(host, "detailsView")).gameObject;
            var pointer = new PointerEventData(null) { pointerId = 2, position = new Vector2(50, 50) };
            ExecuteEvents.Execute(drag, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = new Vector2(50, 250);
            ExecuteEvents.Execute(drag, pointer, ExecuteEvents.endDragHandler);
            Assert.That(((RectTransform)Field(host, "details")).gameObject.activeSelf, Is.False);
            Assert.That(((Button)Field(host, "apply")).interactable, Is.True);

            Call(host, "RequestBack");
            Assert.That(((RectTransform)Field(host, "modal")).gameObject.activeSelf, Is.True);
            var choices = (Button[])Field(host, "choices");
            choices[2].onClick.Invoke();
            ((Button)Field(host, "apply")).onClick.Invoke();
            Assert.That(Progress.Spent, Is.EqualTo(1));
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.False);
            Assert.That(entry.interactable, Is.True);
            yield return null;
            Call(host, "RequestBack");
            Assert.That(((RectTransform)Field(host, "screen")).gameObject.activeSelf, Is.False);
            Assert.That(goTrait.activeInHierarchy, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }
}
#endif
