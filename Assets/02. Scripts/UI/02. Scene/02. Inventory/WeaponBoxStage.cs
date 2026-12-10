using UnityEngine;
using UnityEngine.UI;
using static WeaponBoxPresentation;

[DisallowMultipleComponent]
internal sealed class WeaponBoxStage : MonoBehaviour
{
    [SerializeField] private Texture2D floor, outerRunes, innerRunes, seal, groundGlow;
    [SerializeField] private Texture2D beamCore, beamOuter, streak, spark, lightning, flash, shockwave;
    [SerializeField] private Texture2D glowNoise, chronicleGlowNoise;
    [SerializeField] private Shader beamShader, additiveShader, borderShader;

    private static readonly Vector2 Center = new Vector2(0.5f, 0.34f);
    private static readonly Color RuneColor = new Color(0.56f, 0.74f, 0.94f);
    private static readonly int BeamTint = Shader.PropertyToID("_BeamTint");
    private static readonly int BeamWidth = Shader.PropertyToID("_BeamWidth");
    private static readonly int BeamPower = Shader.PropertyToID("_BeamPower");
    private static readonly int Reveal = Shader.PropertyToID("_Reveal");

    private RectTransform world, circle;
    private RawImage stone, ground, outer, inner, emblem, beam, bolt, strike, ring;
    private RawImage[] gathering, sparks;
    private Material beamMaterial, additiveMaterial;
    private bool special;
    private Color rarityColor;
    private float width, height, diameter;
    private float bladeRotation;
    private Sprite currentSilhouette;
    private Vector2 normalizedTip;
    internal Image Silhouette { get; private set; }
    internal Shader BorderShader => borderShader;
    internal Texture2D GlowNoise => glowNoise;
    internal Texture2D SmoothGlowNoise => chronicleGlowNoise;

    internal void Build()
    {
        var sky = WeaponCodexLayout.Surface("Darkness", transform, new Color32(2, 5, 9, 255));
        TraitScreen.Stretch(sky.rectTransform);
        world = TraitScreen.Box("Summon World", transform);
        TraitScreen.Stretch(world);
        world.pivot = Center;

        additiveMaterial = new Material(additiveShader);
        additiveMaterial.SetColor("_Color", Color.white);
        additiveMaterial.SetFloat("_WhiteCore", 0);
        beamMaterial = new Material(beamShader);
        beamMaterial.SetTexture("_CoreTex", beamCore);
        stone = Layer("Stone Floor", world, floor, false);
        stone.rectTransform.anchorMin = stone.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        stone.rectTransform.pivot = new Vector2(0.5f, 0f);

        ground = Layer("Ground Glow", world, groundGlow);
        circle = TraitScreen.Box("Summoning Circle", world);
        outer = Layer("Outer Runes", circle, outerRunes);
        inner = Layer("Inner Geometry", circle, innerRunes);
        emblem = Layer("Sword Seal", circle, seal);
        TraitScreen.Stretch(outer.rectTransform);
        TraitScreen.Stretch(inner.rectTransform);
        TraitScreen.Stretch(emblem.rectTransform);

        gathering = MakeParticles("Gathering Streak", 14, streak);
        beam = Layer("Beam Quad", world, beamOuter, false);
        beam.material = beamMaterial;
        bolt = Layer("Falling Lightning", world, lightning);
        Silhouette = WeaponCodexLayout.Surface("Reward Silhouette", world, Color.clear);
        Silhouette.preserveAspect = true;
        strike = Layer("Impact Flash", world, flash);
        ring = Layer("Shockwave", world, shockwave);
        sparks = MakeParticles("Impact Spark", 26, spark);
        ResetToBackdrop();
    }

    private RawImage Layer(string label, Transform parent, Texture2D texture, bool additive = true)
    {
        var layer = TraitScreen.Box(label, parent).gameObject.AddComponent<RawImage>();
        layer.raycastTarget = false;
        layer.texture = texture;
        if (additive) layer.material = additiveMaterial;
        return layer;
    }

    private RawImage[] MakeParticles(string label, int count, Texture2D texture)
    {
        var result = new RawImage[count];
        for (int i = 0; i < count; i++) result[i] = Layer(label, world, texture);
        return result;
    }

    internal void Begin(ERarity rarity, Weapon representative)
    {
        special = IsSpecial(rarity);
        rarityColor = BeamColor(rarity);
        bladeRotation = BladeRotation(representative?.AddressableKey);
        currentSilhouette = null;
        normalizedTip = new Vector2(0, -0.44f);
        ResetToBackdrop();
        Silhouette.sprite = null;
        Silhouette.color = Color.clear;
        Render(0);
    }

    internal void Render(float time)
    {
        Layout();
        float start = Smooth(time, 0, 0.25f);
        Show(stone, Color.white, start);
        float gather = Smooth(time, 0.25f, BeamStart);
        float fade = 1f - Smooth(time, 1.45f, 1.89f);
        float settle = Smooth(time, Impact, Impact + 0.08f);
        world.localScale = Vector3.one * (1 + 0.10f * gather * (1 - settle));
        float spring = Range(time, Impact, Impact + 0.12f);
        float shake = time >= Impact ? (1 - spring) * width * (special ? 0.018f : 0.010f) : 0;
        world.anchoredPosition = new Vector2(Mathf.Sin(spring * 29) * shake, Mathf.Sin(spring * 39) * shake * 0.55f);
        outer.rectTransform.localRotation = Quaternion.Euler(0, 0, -34 * gather);
        inner.rectTransform.localRotation = Quaternion.Euler(0, 0, 22 * gather);
        bool rarityRevealed = time >= DropStart;
        var hue = rarityRevealed ? rarityColor : Color.white;
        var runeTint = Color.Lerp(rarityRevealed ? rarityColor : RuneColor, RuneColor, 1 - fade);
        Show(outer, runeTint, start * Mathf.Lerp(0.47f + gather * 0.22f, 0.28f, 1 - fade));
        Show(inner, runeTint, start * Mathf.Lerp(0.40f + gather * 0.24f, 0.24f, 1 - fade));
        Show(emblem, runeTint, start * Mathf.Lerp(0.60f, 0.34f, 1 - fade));

        float beamAlpha = Smooth(time, BeamStart, BeamStart + 0.16f) * fade;
        Show(ground, hue, beamAlpha * (special ? 0.62f : 0.44f));
        SetVisible(beam, beamAlpha > 0);
        if (beam.enabled)
        {
            beamMaterial.SetColor(BeamTint, hue);
            beamMaterial.SetFloat(BeamPower, beamAlpha * (special ? 1.55f : 1.05f));
            beamMaterial.SetFloat(BeamWidth, (special ? 1.08f : 0.83f) * Mathf.Lerp(0.7f, 1f, beamAlpha));
            beamMaterial.SetFloat(Reveal, Smooth(time, BeamStart, BeamStart + 0.19f));
        }

        float drop = Range(time, DropStart, Impact);
        float weaponLift = Mathf.Lerp(height * 0.79f, 0, drop * drop);
        var weaponRect = Silhouette.rectTransform;
        TrackBladeTip();
        weaponRect.anchoredPosition = Vector2.up * weaponLift - normalizedTip * (diameter * 0.48f);
        weaponRect.localRotation = Quaternion.Euler(0, 0, bladeRotation);
        Silhouette.enabled = rarityRevealed && time < 1.83f && Silhouette.sprite != null;
        Show(bolt, hue, Mathf.Sin(drop * Mathf.PI) * 0.86f);

        float burst = Range(time, Impact, 1.53f);
        float wave = Range(time, Impact, 1.72f);
        Show(strike, Color.Lerp(hue, Color.white, 0.63f), time >= Impact ? (1 - burst) * (1 - burst) : 0);
        float radius = diameter * Mathf.Lerp(0.21f, special ? 1.32f : 1.08f, Mathf.Sqrt(wave));
        ring.rectTransform.sizeDelta = new Vector2(radius, radius * 0.37f);
        Show(ring, hue, time >= Impact ? 0.75f * (1 - wave) : 0);
        RenderParticles(time, hue);
    }

    private void RenderParticles(float time, Color hue)
    {
        for (int i = 0; i < gathering.Length; i++)
        {
            float p = Range(time, 0.24f + i * 0.016f, 0.76f + i * 0.004f);
            var layer = gathering[i];
            float opacity = (special || i < 9) ? Mathf.Sin(p * Mathf.PI) * 0.63f : 0;
            Show(layer, RuneColor, opacity);
            if (!layer.enabled) continue;
            var heading = Direction(i);
            float distance = diameter * (0.74f - 0.70f * p);
            layer.rectTransform.anchoredPosition = new Vector2(heading.x * distance, heading.y * distance * 0.54f);
            layer.rectTransform.sizeDelta = new Vector2(diameter * 0.027f, diameter * (0.09f + 0.13f * p));
            layer.rectTransform.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, layer.rectTransform.anchoredPosition));
        }

        for (int i = 0; i < sparks.Length; i++)
        {
            float p = Range(time, Impact + i % 4 * 0.011f, 1.68f + i % 5 * 0.028f);
            var layer = sparks[i];
            float opacity = p > 0 && (special || i < 14) ? (1f - p) * 0.89f : 0;
            Show(layer, hue, opacity);
            if (!layer.enabled) continue;
            var heading = Direction(i);
            float distance = diameter * p * (0.35f + i % 5 * 0.11f);
            layer.rectTransform.anchoredPosition = new Vector2(heading.x * distance,
                heading.y * distance * 0.39f + diameter * p * (1 - p) * 0.21f);
            layer.rectTransform.sizeDelta = Vector2.one * diameter * (0.019f + i % 4 * 0.006f);
        }
    }


    private void TrackBladeTip()
    {
        var art = Silhouette.sprite;
        if (art == null || art == currentSilhouette) return;
        currentSilhouette = art;

        // Convert the sprite outline to the same square, aspect-fit space as Image.
        // Align the lowest visible part with the centre of the magic circle.
        Vector2 size = art.rect.size;
        float pixelsToFit = art.pixelsPerUnit / Mathf.Max(size.x, size.y);
        Vector2 centerOffset = (art.pivot - size * 0.5f) / art.pixelsPerUnit;
        var rotation = Quaternion.Euler(0, 0, bladeRotation);
        var outline = art.vertices;
        float lowest = float.PositiveInfinity;
        for (int i = 0; i < outline.Length; i++)
        {
            outline[i] = rotation * ((outline[i] + centerOffset) * pixelsToFit);
            lowest = Mathf.Min(lowest, outline[i].y);
        }

        float horizontal = 0;
        int nearTip = 0;
        foreach (var vertex in outline)
        {
            if (vertex.y > lowest + 0.018f) continue;
            horizontal += vertex.x;
            nearTip++;
        }
        if (nearTip > 0) normalizedTip = new Vector2(horizontal / nearTip, lowest);
    }

    // Most sword sprites face down-left. A few existing illustrations use
    // another orientation and can still share the same descent and pivot.
    private static float BladeRotation(string address) => address switch
    {
        "Master Sword" => 0f,
        "Dragon Slayer" => -90f,
        "Iron Chain Fang" => 135f,
        "Fragarach" or "Jeweled Sword" or "Sword of Admiral Yi Sun-sin 1" => -135f,
        _ => 45f
    };

    private static Vector2 Direction(int index)
    {
        const float GoldenAngle = 2.399963f;
        return new Vector2(Mathf.Cos(index * GoldenAngle), Mathf.Sin(index * GoldenAngle));
    }

    private void Layout()
    {
        var rect = ((RectTransform)transform).rect;
        if (rect.width == width && rect.height == height) return;
        width = rect.width;
        height = rect.height;
        diameter = Mathf.Min(width * 0.89f, height * 0.67f);
        float floorHeight = Mathf.Max(width * 0.5f, height * 0.60f);
        stone.rectTransform.sizeDelta = new Vector2(floorHeight * 2f, floorHeight);
        Place(circle, diameter, diameter, Vector2.zero);
        circle.localScale = new Vector3(1, 0.37f, 1);
        Place(ground.rectTransform, diameter * 1.23f, diameter * 0.48f, Vector2.zero);
        float beamHeight = height * 0.70f;
        Place(beam.rectTransform, diameter * 0.73f, beamHeight, Vector2.up * (beamHeight * 0.375f));
        Place(bolt.rectTransform, diameter * 0.28f, height * 0.50f, Vector2.up * (height * 0.25f));
        Place(Silhouette.rectTransform, diameter * 0.48f, diameter * 0.48f, Vector2.zero);
        Place(strike.rectTransform, diameter * 0.40f, diameter * 0.23f, Vector2.zero);
        Place(ring.rectTransform, 0, 0, Vector2.zero);
        foreach (var layer in gathering) Place(layer.rectTransform, 0, 0, Vector2.zero);
        foreach (var layer in sparks) Place(layer.rectTransform, 0, 0, Vector2.zero);
    }

    private static void Place(RectTransform rect, float w, float h, Vector2 offset)
    {
        rect.anchorMin = rect.anchorMax = Center;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = offset;
    }

    private static void SetVisible(Graphic layer, bool visible)
    {
        if (layer.enabled != visible) layer.enabled = visible;
    }

    private static void Show(Graphic layer, Color tint, float opacity)
    {
        SetVisible(layer, opacity > 0.002f);
        if (layer.enabled)
        {
            tint.a = opacity;
            layer.color = tint;
        }
    }

    internal void ResetToBackdrop()
    {
        if (world == null) return;
        Layout();
        world.localScale = Vector3.one;
        world.anchoredPosition = Vector2.zero;
        outer.rectTransform.localRotation = inner.rectTransform.localRotation = Quaternion.identity;
        Show(stone, Color.white, 1);
        Show(outer, RuneColor, 0.28f);
        Show(inner, RuneColor, 0.24f);
        Show(emblem, RuneColor, 0.34f);
        ground.enabled = beam.enabled = bolt.enabled = strike.enabled = ring.enabled = Silhouette.enabled = false;
        Silhouette.sprite = null;
        Silhouette.color = Color.clear;
        foreach (var element in gathering) element.enabled = false;
        foreach (var element in sparks) element.enabled = false;
    }

    private void OnDestroy()
    {
        if (additiveMaterial != null) Destroy(additiveMaterial);
        if (beamMaterial != null) Destroy(beamMaterial);
    }
}
