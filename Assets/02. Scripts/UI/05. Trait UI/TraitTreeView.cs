using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using TMPro;
using Traits;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TraitTreeView
{
    internal const float CardWidth = 74;
    internal const float CardHeight = CardWidth * 4 / 3;
    private const float ColumnPitch = 88;
    private const float RowGap = 38;

    private sealed class Stage
    {
        public int Threshold;
        public string Name;
        public Image Background;
        public Image Left;
        public Image Right;
        public TMP_Text Label;
        public bool Unlocked;
        public Tween Transition;
    }

    private sealed class Dependency
    {
        public string From;
        public string To;
        public TraitLineGraphic Graphic;
        public Color Normal;
        public Tween Feedback;
    }

    private readonly RectTransform tree;
    private readonly RectTransform backgrounds;
    private readonly RectTransform dividers;
    private readonly RectTransform paths;
    private readonly RectTransform cards;
    private readonly RectTransform selection;
    private readonly TMP_FontAsset font;
    private readonly TraitTreePresentation presentation;
    private readonly Dictionary<string, TraitNodeView> nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rect> bounds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> unlockedNodes = new(StringComparer.Ordinal);
    private readonly List<Stage> stages = new();
    private readonly List<Dependency> dependencies = new();
    private readonly List<Rect> labelBounds = new();
    private readonly HashSet<int> changedStages = new();
    private TraitDefinition[] visible = Array.Empty<TraitDefinition>();
    private TraitCatalog catalog;
    private TraitNodeView selected;

    public TraitTreeView(RectTransform tree, TMP_FontAsset font, TraitTreePresentation presentation)
    {
        this.tree = tree;
        this.font = font;
        this.presentation = presentation;
        backgrounds = (RectTransform)tree.Find("Stage Backgrounds");
        dividers = (RectTransform)tree.Find("Stage Dividers");
        paths = (RectTransform)tree.Find("Dependencies");
        cards = (RectTransform)tree.Find("Cards");
        selection = (RectTransform)tree.Find("Selection");
    }

    public TraitNodeView FindNode(string id) => id != null && nodes.TryGetValue(id, out var node) ? node : null;

    public void Select(string id)
    {
        selected?.Deselect();
        selected = FindNode(id);
        selected?.Select(selection);
    }

    public string StageName(TraitDefinition trait) => presentation.StageName(trait.Category, trait.RequiredSpentPoints);

    public float Build(TraitCatalog source, string category, TraitNodeView prefab, Action<string> pick)
    {
        Clear();
        catalog = source;
        visible = source.Definitions.Where(trait => trait.Category == category)
            .OrderBy(trait => trait.DisplayOrder).ThenBy(trait => trait.Id, StringComparer.Ordinal).ToArray();
        float top = 0;
        foreach (var group in visible.GroupBy(trait => trait.RequiredSpentPoints).OrderByDescending(group => group.Key))
        {
            var members = group.ToArray();
            float start = top;
            int rows = (members.Length + 3) / 4;
            top += 54 + rows * (CardHeight + RowGap);
            AddStage(category, group.Key, start, top - start);
            for (int i = 0; i < members.Length; i++)
            {
                float y = -(start + 51 + (i / 4) * (CardHeight + RowGap) + CardHeight / 2);
                int count = Math.Min(4, members.Length - (i / 4) * 4);
                float column = presentation.Column(members[i].Id, i % 4 - (count - 1) / 2f);
                float x = column * ColumnPitch;
                BindNode(members[i], prefab, pick, new Vector2(x, y));
            }
        }

        foreach (var trait in visible)
            foreach (string prerequisite in trait.PrerequisiteIds)
                if (bounds.ContainsKey(prerequisite))
                    AddDependency(prerequisite, trait.Id);

        return top;
    }

    private void AddStage(string category, int threshold, float start, float height)
    {
        string name = presentation.StageName(category, threshold);
        var background = TraitScreen.Box(name ?? $"{threshold} PT", backgrounds);
        TraitScreen.Band(background, true, start, height);
        var band = TraitScreen.Box("Stage divider", dividers);
        TraitScreen.Band(band, true, start + 9, 28);
        var label = TraitScreen.Text("Stage status", band, font, "", 15, TextAlignmentOptions.Center);
        TraitNodeView.Anchor(label.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(154, 24));
        labelBounds.Add(new Rect(-78, -(start + 36), 156, 26));
        stages.Add(new Stage
        {
            Threshold = threshold, Name = name, Background = Image(background),
            Label = label, Left = Divider(band, 0, 0.5f, 10, 82, "Left"),
            Right = Divider(band, 0.5f, 1, 82, 10, "Right")
        });
    }

    private static Image Divider(RectTransform band, float min, float max, float left, float right, string name)
    {
        var line = TraitScreen.Box(name, band);
        line.anchorMin = new Vector2(min, 0.5f);
        line.anchorMax = new Vector2(max, 0.5f);
        line.offsetMin = new Vector2(left, -0.75f);
        line.offsetMax = new Vector2(-right, 0.75f);
        return Image(line);
    }

    private static Image Image(RectTransform rect)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private void BindNode(TraitDefinition trait, TraitNodeView prefab, Action<string> pick, Vector2 position)
    {
        var node = UnityEngine.Object.Instantiate(prefab, cards, false);
        node.name = $"Trait {trait.Id}";
        TraitNodeView.Anchor((RectTransform)node.transform, new Vector2(0.5f, 1), position, new Vector2(CardWidth, CardHeight));
        node.Bind(font, trait, () => pick(trait.Id));
        nodes.Add(trait.Id, node);
        bounds.Add(trait.Id, new Rect(position - new Vector2(CardWidth, CardHeight) / 2, new Vector2(CardWidth, CardHeight)));
    }

    private void AddDependency(string from, string to)
    {
        var first = bounds[from];
        var last = bounds[to];
        var start = new Vector2(first.center.x, first.yMax + 2);
        var end = new Vector2(last.center.x, last.yMin - 2);
        float depart = start.y + 10;
        float arrive = end.y - 15;
        var direct = new[] { start, end };
        var elbow = new[] { start, new Vector2(start.x, arrive), new Vector2(end.x, arrive), end };
        Vector2[] route = Mathf.Approximately(start.x, end.x) && IsClear(direct, from, to) ? direct : null;
        if (route == null && depart <= arrive && IsClear(elbow, from, to))
            route = elbow;

        if (route == null)
        {
            // Between rows and in the side gutters, even long links can bypass cards and stage labels.
            float[] gutters = { -181, -104, -66, -22, 22, 66, 104, 181 };
            foreach (float x in gutters.OrderBy(x => Mathf.Abs(x - start.x) + Mathf.Abs(x - end.x)))
            {
                var candidate = new[] { start, new Vector2(start.x, depart), new Vector2(x, depart),
                    new Vector2(x, arrive), new Vector2(end.x, arrive), end };
                if (IsClear(candidate, from, to))
                {
                    route = candidate;
                    break;
                }
            }

            route ??= new[] { start, new Vector2(start.x, depart), new Vector2(-181, depart),
                new Vector2(-181, arrive), new Vector2(end.x, arrive), end };
        }

        var line = TraitScreen.Box($"{from} → {to}", paths).gameObject.AddComponent<TraitLineGraphic>();
        line.rectTransform.pivot = new Vector2(0.5f, 1);
        TraitScreen.Stretch(line.rectTransform);
        line.raycastTarget = false;
        line.SetPath(route);
        dependencies.Add(new Dependency { From = from, To = to, Graphic = line });
    }

    private bool IsClear(Vector2[] route, string from, string to)
    {
        for (int i = 1; i < route.Length; i++)
        {
            Vector2 min = Vector2.Min(route[i - 1], route[i]) - Vector2.one * 2;
            Vector2 max = Vector2.Max(route[i - 1], route[i]) + Vector2.one * 2;
            Rect segment = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            if (labelBounds.Any(rect => rect.Overlaps(segment)))
                return false;
            foreach (var (id, card) in bounds)
            {
                if (id == from || id == to)
                    continue;
                var padding = new Vector2(9, 9);
                if (Rect.MinMaxRect(card.xMin - padding.x, card.yMin - padding.y, card.xMax + padding.x, card.yMax + padding.y).Overlaps(segment))
                    return false;
            }
        }

        return true;
    }

    public bool Refresh(TraitEditSession session, bool animate)
    {
        int spent = session.Spent;
        changedStages.Clear();
        foreach (var stage in stages)
        {
            bool unlocked = spent >= stage.Threshold;
            if (unlocked && !stage.Unlocked && animate)
                changedStages.Add(stage.Threshold);
            RenderStage(stage, spent, unlocked, animate && unlocked != stage.Unlocked);
            stage.Unlocked = unlocked;
        }

        foreach (var trait in visible)
        {
            bool unlocked = !session.UnmetRequirements(trait).Any();
            bool reveal = unlocked && changedStages.Contains(trait.RequiredSpentPoints) &&
                unlockedNodes.TryGetValue(trait.Id, out bool wasUnlocked) && !wasUnlocked;
            nodes[trait.Id].Show(session.Rank(trait.Id), trait.MaxRank, unlocked, reveal);
            unlockedNodes[trait.Id] = unlocked;
        }

        foreach (var dependency in dependencies)
        {
            catalog.TryGet(dependency.From, out var prerequisite);
            dependency.Normal = session.Rank(dependency.From) >= prerequisite.MaxRank ? TraitScreen.Accent : new Color(0.41f, 0.48f, 0.52f);
            if (dependency.Feedback == null)
                dependency.Graphic.color = dependency.Normal;
        }
        return changedStages.Count != 0;
    }

    private static void RenderStage(Stage stage, int spent, bool unlocked, bool transition)
    {
        string status = unlocked ? "해금 완료" : $"{spent}/{stage.Threshold} PT";
        stage.Label.text = stage.Name == null ? status : $"{stage.Name}  •  {status}";
        stage.Label.color = unlocked ? TraitScreen.Accent : TraitScreen.Muted;
        Color fill = unlocked ? new Color(0.16f, 0.22f, 0.25f) : new Color(0.11f, 0.15f, 0.18f);
        Color line = unlocked ? new Color(0.55f, 0.46f, 0.31f) : new Color(0.30f, 0.38f, 0.43f);
        if (transition)
        {
            stage.Transition?.Kill();
            if (unlocked)
            {
                stage.Left.color = stage.Right.color = Color.Lerp(TraitScreen.Accent, Color.white, 0.30f);
            }
            stage.Transition = DOTween.Sequence().SetUpdate(true)
                .Join(stage.Background.DOColor(fill, 0.38f))
                .Join(stage.Left.DOColor(line, 0.38f)).Join(stage.Right.DOColor(line, 0.38f))
                .OnComplete(() => stage.Transition = null);
        }
        else if (stage.Transition == null)
        {
            stage.Background.color = fill;
            stage.Left.color = stage.Right.color = line;
        }
    }

    public void PlayBlocked(string from, IReadOnlyList<string> blocked)
    {
        foreach (string id in blocked)
            FindNode(id)?.PlayBlocked();

        foreach (var dependency in dependencies)
        {
            if (dependency.From != from || !blocked.Contains(dependency.To))
                continue;
            dependency.Feedback?.Kill();
            dependency.Graphic.color = TraitNodeView.Impact;
            dependency.Feedback = DOTween.To(() => 0f,
                blend => dependency.Graphic.color = Color.Lerp(TraitNodeView.Impact, dependency.Normal, blend), 1f, 0.32f)
                .SetUpdate(true).OnComplete(() => dependency.Feedback = null);
        }
    }

    public void StopEffects()
    {
        Select(null);
        foreach (var stage in stages)
        {
            stage.Transition?.Kill();
            stage.Transition = null;
        }
        foreach (var dependency in dependencies)
        {
            dependency.Feedback?.Kill();
            dependency.Feedback = null;
        }
    }

    private void Clear()
    {
        StopEffects();
        foreach (var layer in new[] { backgrounds, dividers, paths, cards })
        {
            for (int i = layer.childCount - 1; i >= 0; i--)
            {
                var child = layer.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }
        nodes.Clear();
        bounds.Clear();
        unlockedNodes.Clear();
        stages.Clear();
        dependencies.Clear();
        labelBounds.Clear();
    }
}
