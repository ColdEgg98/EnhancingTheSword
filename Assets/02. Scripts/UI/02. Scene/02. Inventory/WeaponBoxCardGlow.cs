using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class WeaponBoxCardGlow : MaskableGraphic
{
    internal const float Spread = 5f;
    private const int CornerSteps = 4;
    private const int PointsPerCorner = CornerSteps + 1;
    private const int Points = 4 * PointsPerCorner;
    private float strength = 1f;

    internal void SetAppearance(Material sharedMaterial, Color tint, float intensity)
    {
        material = sharedMaterial;
        color = tint;
        strength = intensity;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        Vector2 half = bounds.size * 0.5f;
        if (half.x <= 0 || half.y <= 0) return;

        // The inner perimeter follows the straight card frame. The visible band
        // beyond it has rounded outer corners, and the shader shapes its falloff.
        for (int i = 0; i < Points; i++)
        {
            int corner = i / PointsPerCorner;
            float angle = (corner + (float)(i % PointsPerCorner) / CornerSteps) * Mathf.PI * 0.5f;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var inside = new Vector2(corner == 0 || corner == 3 ? half.x : -half.x, corner < 2 ? half.y : -half.y);
            Add(mesh, inside, half, bounds.center);
            Add(mesh, inside + direction * Spread, half, bounds.center);
        }
        for (int i = 0; i < Points; i++)
        {
            int pair = i * 2;
            int next = (i + 1) % Points * 2;
            mesh.AddTriangle(pair, next, pair + 1);
            mesh.AddTriangle(pair + 1, next, next + 1);
        }
    }

    private void Add(VertexHelper mesh, Vector2 point, Vector2 half, Vector2 center)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = center + point;
        vertex.color = color;
        vertex.uv0 = new Vector4(point.x, point.y, half.x, half.y);
        vertex.uv1 = new Vector4(3f, 0.55f, Spread - 0.4f, strength);
        mesh.AddVert(vertex);
    }
}
