using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Traits;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class TraitLineGraphic : MaskableGraphic
{
    private IReadOnlyList<Vector2[]> strokes;
    private float thickness;
    private bool normalized;
    private bool arrow;

    private Image spriteView;
    private int spriteRequest;

    public void SetTraitIcon(TraitDefinition trait)
    {
        SetIcon(TraitNodeView.IconKey(trait));
        int request = ++spriteRequest;
        if (spriteView != null)
            spriteView.gameObject.SetActive(false);
        if (string.IsNullOrWhiteSpace(trait.IconAddress))
            return;

        if (spriteView == null)
        {
            var spriteRect = TraitScreen.Box("Addressable icon", transform);
            TraitScreen.Stretch(spriteRect);
            spriteView = spriteRect.gameObject.AddComponent<Image>();
            spriteView.raycastTarget = false;
            spriteView.preserveAspect = true;
        }
        LoadSprite(trait.IconAddress, request).Forget();
    }

    private async UniTask LoadSprite(string address, int request)
    {
        var target = spriteView;
        target.sprite = null;
        target.gameObject.SetActive(false);
        await GameManager.Instance.aAResourceManager.SetSpriteAsync(address, target);
        if (this == null || request != spriteRequest || target.sprite == null)
            return;

        target.color = color;
        target.gameObject.SetActive(true);
        SetVerticesDirty();
    }

    public void Tint(Color tint)
    {
        color = tint;
        if (spriteView != null && spriteView.gameObject.activeSelf)
            spriteView.color = tint;
    }

    public void SetPath(Vector2[] path)
    {
        strokes = new[] { Rounded(path) };
        thickness = 2;
        normalized = false;
        arrow = true;
        SetVerticesDirty();
    }

    private static Vector2[] Rounded(Vector2[] path)
    {
        var points = new List<Vector2> { path[0] };
        for (int i = 1; i < path.Length - 1; i++)
        {
            Vector2 center = path[i];
            Vector2 incoming = path[i - 1] - center;
            Vector2 outgoing = path[i + 1] - center;
            float radius = Mathf.Min(5, Mathf.Min(incoming.magnitude, outgoing.magnitude) / 2);
            if (radius <= 0 || Mathf.Abs(Vector2.Dot(incoming.normalized, outgoing.normalized)) > 0.01f)
                continue;

            Vector2 start = center + incoming.normalized * radius;
            Vector2 end = center + outgoing.normalized * radius;
            for (int j = 0; j <= 4; j++)
            {
                float t = j / 4f;
                points.Add(Vector2.Lerp(Vector2.Lerp(start, center, t), Vector2.Lerp(center, end, t), t));
            }
        }

        points.Add(path[path.Length - 1]);
        return points.ToArray();
    }

    public void SetIcon(string key)
    {
        strokes = key switch
        {
            "lock" => new[] { Path(0.24f, 0.14f, 0.76f, 0.14f, 0.76f, 0.52f, 0.24f, 0.52f, 0.24f, 0.14f),
                Path(0.35f, 0.52f, 0.35f, 0.68f, 0.42f, 0.79f, 0.58f, 0.79f, 0.65f, 0.68f, 0.65f, 0.52f) },
            "강화" or "sword" => new[] { Path(0.26f, 0.25f, 0.19f, 0.18f, 0.25f, 0.11f, 0.33f, 0.20f),
                Path(0.27f, 0.41f, 0.46f, 0.22f),
                Path(0.34f, 0.34f, 0.69f, 0.77f, 0.84f, 0.84f, 0.78f, 0.69f, 0.41f, 0.27f) },
            "shield" => new[] { Path(0.18f, 0.73f, 0.50f, 0.84f, 0.82f, 0.73f, 0.78f, 0.40f,
                0.67f, 0.24f, 0.50f, 0.14f, 0.33f, 0.24f, 0.22f, 0.40f, 0.18f, 0.73f) },
            "guard" => new[] { Path(0.18f, 0.73f, 0.50f, 0.84f, 0.82f, 0.73f, 0.78f, 0.40f,
                0.67f, 0.24f, 0.50f, 0.14f, 0.33f, 0.24f, 0.22f, 0.40f, 0.18f, 0.73f),
                Path(0.5f, 0.66f, 0.5f, 0.32f), Path(0.36f, 0.50f, 0.64f, 0.50f) },
            "hourglass" => new[] { Path(0.24f, 0.15f, 0.76f, 0.15f), Path(0.24f, 0.84f, 0.76f, 0.84f),
                Path(0.31f, 0.15f, 0.31f, 0.32f, 0.69f, 0.67f, 0.69f, 0.84f),
                Path(0.69f, 0.15f, 0.69f, 0.32f, 0.31f, 0.67f, 0.31f, 0.84f) },
            "echo" => new[] { Path(0.17f, 0.66f, 0.31f, 0.75f, 0.52f, 0.75f, 0.62f, 0.67f, 0.62f, 0.55f),
                Path(0.48f, 0.64f, 0.62f, 0.54f, 0.73f, 0.64f),
                Path(0.83f, 0.34f, 0.69f, 0.25f, 0.48f, 0.25f, 0.38f, 0.33f, 0.38f, 0.45f),
                Path(0.52f, 0.36f, 0.38f, 0.46f, 0.27f, 0.36f) },
            "flame" => new[] { Path(0.50f, 0.86f, 0.53f, 0.63f, 0.65f, 0.71f, 0.77f, 0.51f,
                0.77f, 0.35f, 0.64f, 0.19f, 0.49f, 0.14f, 0.34f, 0.19f, 0.22f, 0.34f, 0.24f, 0.49f,
                0.39f, 0.65f, 0.50f, 0.86f), Path(0.49f, 0.17f, 0.40f, 0.30f, 0.51f, 0.47f, 0.60f, 0.31f, 0.49f, 0.17f) },
            "target" => new[] { Path(0.50f, 0.78f, 0.69f, 0.69f, 0.78f, 0.50f, 0.69f, 0.31f,
                0.50f, 0.22f, 0.31f, 0.31f, 0.22f, 0.50f, 0.31f, 0.69f, 0.50f, 0.78f),
                Path(0.50f, 0.92f, 0.50f, 0.66f), Path(0.50f, 0.34f, 0.50f, 0.08f),
                Path(0.08f, 0.50f, 0.34f, 0.50f), Path(0.66f, 0.50f, 0.92f, 0.50f) },
            "bond" => new[] { Path(0.15f, 0.48f, 0.36f, 0.70f, 0.55f, 0.51f, 0.35f, 0.30f, 0.15f, 0.48f),
                Path(0.45f, 0.49f, 0.65f, 0.70f, 0.85f, 0.52f, 0.64f, 0.30f, 0.45f, 0.49f) },
            "focus" => new[] { Path(0.16f, 0.5f, 0.30f, 0.66f, 0.50f, 0.74f, 0.70f, 0.66f, 0.84f, 0.50f,
                0.70f, 0.34f, 0.50f, 0.26f, 0.30f, 0.34f, 0.16f, 0.50f),
                Path(0.50f, 0.62f, 0.61f, 0.50f, 0.50f, 0.38f, 0.39f, 0.50f, 0.50f, 0.62f) },
            _ => new[] { Path(0.50f, 0.88f, 0.60f, 0.60f, 0.88f, 0.50f, 0.60f, 0.40f,
                0.50f, 0.12f, 0.40f, 0.40f, 0.12f, 0.50f, 0.40f, 0.60f, 0.50f, 0.88f) }
        };
        thickness = 1.8f;
        normalized = true;
        arrow = false;
        SetVerticesDirty();
    }

    private static Vector2[] Path(params float[] coordinates)
    {
        var points = new Vector2[coordinates.Length / 2];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Vector2(coordinates[2 * i], coordinates[2 * i + 1]);
        return points;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (strokes == null || (spriteView != null && spriteView.gameObject.activeSelf))
            return;

        foreach (var stroke in strokes)
        {
            Vector2 previous = Position(stroke[0]);
            for (int i = 1; i < stroke.Length; i++)
            {
                Vector2 next = Position(stroke[i]);
                Vector2 offset = Vector2.Perpendicular((next - previous).normalized) * (thickness / 2);
                int index = mesh.currentVertCount;
                mesh.AddVert(previous - offset, color, Vector2.zero);
                mesh.AddVert(previous + offset, color, Vector2.zero);
                mesh.AddVert(next + offset, color, Vector2.zero);
                mesh.AddVert(next - offset, color, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
                if (i < stroke.Length - 1)
                    Join(mesh, next);
                previous = next;
            }

            if (arrow)
                Arrow(mesh, previous, (previous - Position(stroke[stroke.Length - 2])).normalized);
        }
    }

    private Vector2 Position(Vector2 point)
    {
        if (!normalized)
            return point;
        Rect bounds = rectTransform.rect;
        return bounds.min + Vector2.Scale(bounds.size, point);
    }

    private void Join(VertexHelper mesh, Vector2 center)
    {
        const int segments = 8;
        int index = mesh.currentVertCount;
        mesh.AddVert(center, color, Vector2.zero);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * (2 * Mathf.PI / segments);
            var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (thickness / 2);
            mesh.AddVert(center + radial, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1 + i, index + 1 + (i + 1) % segments);
        }
    }

    private void Arrow(VertexHelper mesh, Vector2 tip, Vector2 direction)
    {
        int index = mesh.currentVertCount;
        Vector2 basePoint = tip - direction * 8;
        Vector2 wing = Vector2.Perpendicular(direction) * 4;
        mesh.AddVert(tip, color, Vector2.zero);
        mesh.AddVert(basePoint + wing, color, Vector2.zero);
        mesh.AddVert(basePoint - wing, color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
    }
}
