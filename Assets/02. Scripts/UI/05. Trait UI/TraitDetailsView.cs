using System;
using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using Traits;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TraitDetailsView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float HeaderHeight = 49;
    private const float ControlsHeight = 52;
    private int? activePointer;
    private Vector2 start;
    private RectTransform panel;
    private ScrollRect scroll;
    private TMP_Text nameLabel;
    private TMP_Text stageLabel;
    private TMP_Text rankLabel;
    private TMP_Text explanation;
    private TMP_Text investment;
    private TraitLineGraphic icon;
    private Button plus;
    private Button minus;
    private Outline outline;
    private Sequence feedback;
    private string traitId;

    public Action Dismiss { get; set; }
    internal float Height => panel.sizeDelta.y;

    internal static TraitDetailsView Build(RectTransform root, TMP_FontAsset font, Action dismiss, Action invest, Action refund)
    {
        var handle = TraitScreen.Box("Dismiss details", root);
        TraitScreen.Band(handle, false, 0, 14);
        var touch = handle.gameObject.AddComponent<Image>();
        touch.color = Color.clear;
        var bar = TraitScreen.Box("Handle bar", handle);
        TraitNodeView.Anchor(bar, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38, 3));
        var barImage = bar.gameObject.AddComponent<Image>();
        barImage.color = TraitScreen.Muted;
        barImage.raycastTarget = false;

        var view = handle.gameObject.AddComponent<TraitDetailsView>();
        view.Dismiss = dismiss;
        view.Bind(root, font, invest, refund);
        return view;
    }

    private void Bind(RectTransform root, TMP_FontAsset font, Action invest, Action refund)
    {
        panel = root;
        panel.gameObject.AddComponent<Image>().color = TraitScreen.Panel;
        outline = panel.gameObject.AddComponent<Outline>();
        outline.effectDistance = new Vector2(1, -1);
        outline.effectColor = new Color(0.50f, 0.62f, 0.68f);

        var header = TraitScreen.Box("Detail summary", panel);
        TraitScreen.Band(header, true, 0, HeaderHeight);
        var iconRect = TraitScreen.Box("Selected icon", header);
        TraitNodeView.Anchor(iconRect, new Vector2(0, 0.5f), new Vector2(29, 0), new Vector2(34, 34));
        icon = iconRect.gameObject.AddComponent<TraitLineGraphic>();
        icon.raycastTarget = false;

        nameLabel = TraitScreen.Text("Name", header, font, "", 17, TextAlignmentOptions.Left);
        TraitScreen.Stretch(nameLabel.rectTransform, 54, 55, 3, 19);
        stageLabel = TraitScreen.Text("Stage", header, font, "", 13, TextAlignmentOptions.Left);
        stageLabel.color = TraitScreen.Muted;
        TraitScreen.Stretch(stageLabel.rectTransform, 54, 55, 25, 3);
        rankLabel = TraitScreen.Text("Rank", header, font, "", 17, TextAlignmentOptions.Right);
        rankLabel.color = TraitScreen.Accent;
        TraitScreen.Stretch(rankLabel.rectTransform, 54, 12);

        var separator = TraitScreen.Box("Detail divider", header);
        TraitScreen.Band(separator, false, 2, 1);
        separator.offsetMin += new Vector2(12, 0);
        separator.offsetMax -= new Vector2(12, 0);
        var line = separator.gameObject.AddComponent<Image>();
        line.color = new Color(0.35f, 0.45f, 0.51f);
        line.raycastTarget = false;

        var descriptionArea = TraitScreen.Box("Description scroll", panel);
        TraitScreen.Stretch(descriptionArea, 10, 10, HeaderHeight, ControlsHeight);
        scroll = descriptionArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = TraitScreen.Box("Viewport", descriptionArea);
        TraitScreen.Stretch(viewport);
        var touch = viewport.gameObject.AddComponent<Image>();
        touch.color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = TraitScreen.Box("Content", viewport);
        TraitScreen.Band(content, true, 0, 0);
        explanation = TraitScreen.Text("Effect and requirements", content, font, "", 14, TextAlignmentOptions.TopLeft);
        explanation.enableAutoSizing = false;
        explanation.overflowMode = TextOverflowModes.Overflow;
        TraitScreen.Stretch(explanation.rectTransform, 3, 3, 1, 1);
        scroll.content = content;
        scroll.viewport = viewport;

        var controls = TraitScreen.Box("Investment controls", panel);
        TraitScreen.Band(controls, false, 15, 33);
        minus = TraitScreen.MakeButton(controls, font, "−", refund, out _);
        TraitNodeView.Anchor((RectTransform)minus.transform, new Vector2(0, 0.5f), new Vector2(37, 0), new Vector2(50, 33));
        plus = TraitScreen.MakeButton(controls, font, "+", invest, out _);
        TraitNodeView.Anchor((RectTransform)plus.transform, new Vector2(1, 0.5f), new Vector2(-37, 0), new Vector2(50, 33));
        investment = TraitScreen.Text("Investment", controls, font, "", 13, TextAlignmentOptions.Center);
        TraitScreen.Stretch(investment.rectTransform, 66, 66);
    }

    internal bool Show(TraitDefinition trait, string stage, int rank, bool canReturn, int available, IReadOnlyList<string> requirements, float maxHeight)
    {
        bool newSelection = traitId != trait.Id;
        if (newSelection)
        {
            ResetFeedback();
            icon.SetTraitIcon(trait);
            traitId = trait.Id;
        }

        nameLabel.text = trait.Name;
        stageLabel.text = stage == null ? $"{trait.RequiredSpentPoints} PT" : stage;
        rankLabel.text = $"{rank}/{trait.MaxRank}";
        bool unlocked = requirements.Count == 0;
        icon.Tint(!unlocked ? TraitScreen.Muted : rank == trait.MaxRank ? TraitScreen.Accent : TraitScreen.Ink);
        plus.interactable = unlocked && rank < trait.MaxRank && available > 0;
        minus.interactable = canReturn;
        plus.image.color = plus.interactable ? new Color(0.39f, 0.29f, 0.17f) : TraitScreen.Panel;
        plus.GetComponentInChildren<TMP_Text>().color = plus.interactable ? TraitScreen.Accent : TraitScreen.Muted;
        minus.GetComponentInChildren<TMP_Text>().color = canReturn ? TraitScreen.Ink : TraitScreen.Muted;
        investment.text = unlocked && rank < trait.MaxRank && available == 0 ? "미사용 포인트 부족" : "포인트 투자 · 1 PT";

        bool hasRanks = trait.RankDescriptions?.Count == trait.MaxRank;
        var description = new StringBuilder();
        if (!unlocked)
            description.Append("<color=#A5BAC5><b>해금 조건</b></color>\n").Append(string.Join("\n", requirements)).Append("\n\n");
        description.Append("<color=#A5BAC5><b>현재 효과</b></color>\n");
        description.Append(rank == 0 ? "투자하지 않았습니다." : hasRanks ? trait.RankDescriptions[rank - 1] : trait.Description);
        if (rank < trait.MaxRank)
            description.Append("\n\n<color=#E5BE79><b>다음 레벨</b></color>\n").Append(hasRanks ? trait.RankDescriptions[rank] : trait.Description);
        explanation.text = description.ToString();

        float width = Mathf.Max(1, panel.rect.width - 26);
        float descriptionHeight = explanation.GetPreferredValues(explanation.text, width, 0).y + 4;
        float bodyHeight = Mathf.Min(maxHeight - HeaderHeight - ControlsHeight, descriptionHeight);
        float height = HeaderHeight + ControlsHeight + Mathf.Max(18, bodyHeight);
        bool resized = !Mathf.Approximately(height, Height);
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, descriptionHeight);
        if (newSelection)
        {
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
        }
        return resized || newSelection;
    }

    public void OnBeginDrag(PointerEventData data)
    {
        if (activePointer.HasValue)
            return;
        activePointer = data.pointerId;
        start = data.position;
    }

    public void OnDrag(PointerEventData data) { }

    public void OnEndDrag(PointerEventData data)
    {
        if (activePointer != data.pointerId)
            return;

        activePointer = null;
        data.eligibleForClick = false;
        Vector2 movement = data.position - start;
        float scale = transform.lossyScale.y;
        if (movement.y > 26f * scale && movement.y > Mathf.Abs(movement.x))
            Dismiss?.Invoke();
    }

    public void PlayBlocked()
    {
        ResetFeedback();
        outline.effectColor = TraitNodeView.Impact;
        feedback = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        feedback.Join(panel.DOShakeAnchorPos(0.32f, new Vector2(6, 0), 12, 0, false, true));
        feedback.Join(DOTween.To(() => 0f, blend => outline.effectColor =
            Color.Lerp(TraitNodeView.Impact, new Color(0.50f, 0.62f, 0.68f), blend), 1f, 0.32f));
        feedback.OnComplete(ResetFeedback);
    }

    private void OnDisable()
    {
        activePointer = null;
        traitId = null;
        ResetFeedback();
    }

    private void ResetFeedback()
    {
        var previous = feedback;
        feedback = null;
        previous?.Kill();
        if (panel == null)
            return;
        panel.anchoredPosition = Vector2.zero;
        outline.effectColor = new Color(0.50f, 0.62f, 0.68f);
    }
}
