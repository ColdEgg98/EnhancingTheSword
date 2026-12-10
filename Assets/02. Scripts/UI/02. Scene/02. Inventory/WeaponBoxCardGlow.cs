using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class WeaponBoxCardGlow : MaskableGraphic
{
    private const int CornerSteps = 4;
    private const int PointsPerCorner = CornerSteps + 1;
    private const int Points = 4 * PointsPerCorner;
    private float spread = 5f;

    internal void SetAppearance(Material sharedMaterial, Color tint, float glowWidth)
    {
        material = sharedMaterial;
        color = tint;
        spread = glowWidth;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect bounds = rectTransform.rect;
        Vector2 half = bounds.size * 0.5f;
        if (half.x <= 0 || half.y <= 0) return;
        float radius = Mathf.Min(3f, Mathf.Min(half.x, half.y));
        float horizontal = bounds.width - 2f * radius;
        float vertical = bounds.height - 2f * radius;
        float arc = radius * (Mathf.PI * 0.5f);
        float perimeter = 2f * (horizontal + vertical) + 4f * arc;

        // Duplicate the first pair at phase 1 so interpolation never crosses the phase seam.
        for (int i = 0; i <= Points; i++)
        {
            int point = i % Points;
            int corner = point / PointsPerCorner;
            float cornerPhase = (float)(point % PointsPerCorner) / CornerSteps;
            float angle = (corner + cornerPhase) * Mathf.PI * 0.5f;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var inside = new Vector2(corner == 0 || corner == 3 ? half.x : -half.x, corner < 2 ? half.y : -half.y);
            float distance = (corner / 2) * vertical + ((corner + 1) / 2) * horizontal + (corner + cornerPhase) * arc;
            float phase = i == Points ? 1f : distance / perimeter;
            Add(mesh, inside, half, bounds.center, radius, phase);
            Add(mesh, inside + direction * spread, half, bounds.center, radius, phase);
        }
        for (int i = 0; i < Points; i++)
        {
            int pair = i * 2;
            int next = pair + 2;
            mesh.AddTriangle(pair, next, pair + 1);
            mesh.AddTriangle(pair + 1, next, next + 1);
        }
    }

    private void Add(VertexHelper mesh, Vector2 point, Vector2 half, Vector2 center, float radius, float phase)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = center + point;
        vertex.color = color;
        vertex.uv0 = new Vector4(point.x, point.y, half.x, half.y);
        vertex.uv1 = new Vector4(radius, phase, spread, 0f);
        mesh.AddVert(vertex);
    }
}
