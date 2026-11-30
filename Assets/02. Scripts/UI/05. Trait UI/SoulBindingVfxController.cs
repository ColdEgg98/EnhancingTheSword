using System;
using Coffee.UIExtensions;
using UnityEngine;

[RequireComponent(typeof(UIParticle))]
public sealed class SoulBindingVfxController : MonoBehaviour
{
    private enum Phase { Idle, Holding, Cancelling, Absorbing, Flash }

    [Header("Particle Layers")]
    [SerializeField] private ParticleSystem core, trail, spark, shard, glow, flash;
    [SerializeField] private Material glowMaterial;

    [Header("Spiral")]
    [SerializeField, Min(0.01f)] private float referenceWeaponSize = 200f;
    [SerializeField, Min(0.01f)] private float outerRadius = 123f;
    [SerializeField, Range(0.1f, 1f)] private float verticalRadius = 0.83f;
    [SerializeField, Range(0.05f, 0.8f)] private float gatherStart = 0.22f;
    [SerializeField, Range(0.1f, 0.95f)] private float holdTravel = 0.39f;
    [SerializeField, Min(0.1f)] private float turns = 1.15f;
    [SerializeField, Min(1f)] private float radialAcceleration = 1.75f;
    [SerializeField, Min(1f)] private float angularAcceleration = 1.55f;
    [SerializeField, Range(1, 6)] private int trailSegments = 4;
    [SerializeField, Range(0.01f, 0.45f)] private float trailSpan = 0.31f;
    [SerializeField, Min(0.1f)] private float trailWidth = 27f;
    [SerializeField, Range(0f, 1f)] private float trailOpacity = 0.9f;

    [Header("Appearance")]
    [SerializeField] private Color particleTint = Color.white;
    [SerializeField, Range(0f, 1f)] private float intensity = 0.9f;
    [SerializeField, Range(0f, 1f)] private float chargeGlow = 0.32f;
    [SerializeField, Range(0f, 1f)] private float flashGlow = 0.58f;
    [SerializeField, Min(0.01f)] private float cancelDuration = 0.32f;
    [SerializeField, Min(0.01f)] private float absorptionDuration = 1.25f;
    [SerializeField, Min(0.01f)] private float previewHoldDuration = 1.3f;
    [SerializeField, Min(0)] private int burstSparks = 12, burstShards = 4;

    private UIParticle canvasParticles;
    private ParticleSystem.Particle[] buffer;
    private RectTransform rect, target;
    private Phase phase;
    private float progress, elapsed, previewElapsed, scale;
    private float holdDuration, entryProgressRate;
    private bool preview, progressChanged, startingAbsorption;

    public Material GlowMaterial => glowMaterial;
    public bool IsHolding => phase == Phase.Holding && !preview;
    public event Action Completed;

    private void Awake()
    {
        rect = (RectTransform)transform;
        canvasParticles = GetComponent<UIParticle>();
        int capacity = 1;
        foreach (var system in canvasParticles.particles)
            capacity = Mathf.Max(capacity, system.main.maxParticles);
        buffer = new ParticleSystem.Particle[capacity];
        ResetEffect();
    }

    public void Begin(RectTransform weapon, float holdSeconds)
    {
        ResetEffect();
        target = weapon;
        holdDuration = holdSeconds;
        transform.SetAsLastSibling();
        SetOrigin();
        canvasParticles.enabled = true;
        canvasParticles.Play();
        phase = Phase.Holding;
    }

    public void SetProgress(float value)
    {
        if (phase != Phase.Holding) return;
        float next = Mathf.Clamp01(value);
        progressChanged |= next > progress;
        progress = next;
    }

    public void Confirm()
    {
        if (phase != Phase.Holding) return;
        phase = Phase.Absorbing;
        entryProgressRate = progressChanged && holdDuration > 0f ? 1f / holdDuration : 0f;
        startingAbsorption = true;
        elapsed = 0;
    }

    public void Cancel()
    {
        if (phase != Phase.Holding) return;
        preview = false;
        phase = Phase.Cancelling;
        elapsed = 0;
    }

    public void ResetEffect()
    {
        phase = Phase.Idle;
        preview = progressChanged = startingAbsorption = false;
        progress = elapsed = previewElapsed = entryProgressRate = 0;
        target = null;
        if (canvasParticles == null) return;
        foreach (var system in canvasParticles.particles)
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        canvasParticles.enabled = false;
    }

    // Also used by the existing Soul Will regeneration presentation.
    public void PlayPreview(RectTransform weapon)
    {
        Begin(weapon, previewHoldDuration);
        preview = true;
    }

    [ContextMenu("Play Soul Binding (Play Mode)")]
    private void PlayStandalone()
    {
        if (Application.isPlaying) PlayPreview(transform.parent as RectTransform);
    }

    private void OnDisable() => ResetEffect();

    private void LateUpdate() => Advance(Time.unscaledDeltaTime);

    private void Advance(float deltaTime)
    {
        if (phase == Phase.Idle) return;
        SetOrigin();
        if (preview && phase == Phase.Holding)
        {
            previewElapsed += deltaTime;
            SetProgress(previewElapsed / previewHoldDuration);
            if (progress >= 1f) Confirm();
        }

        // Confirmation can happen during Update, after this frame's hold progress was already applied.
        if (startingAbsorption) startingAbsorption = false;
        else elapsed += deltaTime;
        progressChanged = false;
        switch (phase)
        {
            case Phase.Holding:
                DrawGathering(0, 1);
                break;
            case Phase.Cancelling:
                float fade = 1f - Mathf.Clamp01(elapsed / cancelDuration);
                if (fade > 0) DrawGathering(0, fade * fade);
                else ResetEffect();
                break;
            case Phase.Absorbing:
                float absorption = Mathf.Clamp01(elapsed / absorptionDuration);
                if (absorption < 1f) DrawGathering(Mathf.SmoothStep(0f, 1f, absorption), 1);
                else BeginFlash();
                break;
            case Phase.Flash:
                if (flash.particleCount == 0 && glow.particleCount == 0 &&
                    spark.particleCount == 0 && shard.particleCount == 0)
                {
                    ResetEffect();
                    Completed?.Invoke();
                }
                break;
        }
    }

    private void SetOrigin()
    {
        scale = 1f;
        if (target == null) return;
        rect.position = target.TransformPoint(target.rect.center);
        scale = Mathf.Min(target.rect.width, target.rect.height) / referenceWeaponSize;
    }

    private void DrawGathering(float absorption, float opacity)
    {
        DrawOrbit(core, gatherStart, 1f, 0f, absorption, opacity);
        DrawOrbit(trail, gatherStart, 1f, 0f, absorption, opacity);
        DrawOrbit(spark, 0f, 0.92f, 0.35f, absorption, opacity);
        DrawOrbit(shard, gatherStart, 1.06f, 0.7f, absorption, opacity);

        float growth = Mathf.Lerp(progress, 1f, absorption);
        float size = glow.main.startSizeX.constant * scale * Mathf.Lerp(0.38f, 1f, growth);
        buffer[0] = Particle(Vector2.zero, new Vector2(size, size), 0, chargeGlow * growth * opacity, 1);
        glow.SetParticles(buffer, 1);
    }

    private void DrawOrbit(ParticleSystem system, float start, float radiusScale, float angleOffset,
        float absorption, float opacity)
    {
        var main = system.main;
        bool isTrail = system == trail;
        float fill = Mathf.InverseLerp(start, 1f, progress);
        int limit = Mathf.Min(main.maxParticles, buffer.Length);
        int capacity = isTrail ? Mathf.Min(core.main.maxParticles, buffer.Length) : limit;
        int count = Mathf.CeilToInt(capacity * fill);
        if (isTrail) count = Mathf.Min(count, limit / trailSegments);
        int written = 0;
        for (int i = 0; i < count; i++)
        {
            float birth = (float)i / capacity;
            float visibility = Mathf.SmoothStep(0, 1, (fill - birth) * capacity);
            float spiralStart = Mathf.Max(start, gatherStart) + birth * (1f - gatherStart) * 0.56f;
            float travel = OrbitTravel(spiralStart, absorption);
            float angle = i * 2.3999632f + angleOffset;
            float radius = outerRadius * radiusScale * scale * Mathf.Lerp(0.79f, 1f, Mathf.Repeat(i * 0.618f, 1f));
            Vector2 point = Orbit(travel, angle, radius);
            float alpha = opacity * visibility * Mathf.Lerp(0.25f, 1f, progress) *
                (1f - absorption * absorption * absorption);
            if (isTrail)
            {
                written = DrawTrail(written, point, travel, angle, radius, alpha);
                continue;
            }
            float size = main.startSizeX.constant * scale * Mathf.Lerp(1f, 0.54f, travel);
            float rotation = system == shard ? i * 29f - travel * 120f : 0f;
            buffer[written++] = Particle(point, new Vector2(size, size), rotation, alpha, (uint)(i + 1));
        }
        system.SetParticles(buffer, written);
    }

    private float OrbitTravel(float spiralStart, float absorption)
    {
        float travel = Mathf.InverseLerp(spiralStart, 1f, progress) * holdTravel;
        if (entryProgressRate == 0f || progress <= spiralStart)
            return Mathf.Lerp(travel, 1f, absorption);

        // Carry the last hold-frame velocity into the same spiral and blend it out as absorption takes over.
        float speed = entryProgressRate * holdTravel / (1f - spiralStart);
        float remaining = 1f - travel;
        float blendDuration = Mathf.Min(absorptionDuration * 0.24f, remaining / speed);
        float t = Mathf.Clamp01(elapsed / blendDuration);
        float carriedDistance = speed * blendDuration * 0.5f;
        return travel + carriedDistance * t * (2f - t) + (remaining - carriedDistance) * absorption;
    }

    private int DrawTrail(int written, Vector2 head, float travel, float angle, float radius, float alpha)
    {
        if (travel <= 0f) return written;
        float span = Mathf.Min(trailSpan, travel);
        float width = trailWidth * scale * Mathf.Lerp(1f, 0.55f, travel);
        float fadeIn = Mathf.Clamp01(travel / trailSpan);
        for (int segment = 0; segment < trailSegments; segment++)
        {
            float fraction = (segment + 1f) / trailSegments;
            Vector2 tail = Orbit(travel - span * fraction, angle, radius);
            Vector2 tangent = head - tail;
            // Extend the soft ends so adjacent segments join along the curved path.
            float segmentWidth = width * Mathf.Lerp(1f, 0.44f, fraction);
            Vector2 size = new(tangent.magnitude + segmentWidth * 0.45f, segmentWidth);
            float rotation = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
            float opacity = alpha * trailOpacity * fadeIn * Mathf.Lerp(1f, 0.22f, fraction);
            buffer[written] = Particle((head + tail) * 0.5f, size, rotation, opacity, (uint)(written + 1));
            written++;
            head = tail;
        }
        return written;
    }

    private Vector2 Orbit(float travel, float angle, float radius)
    {
        float distance = radius * (1f - Mathf.Pow(travel, radialAcceleration));
        angle += turns * Mathf.PI * 2f * Mathf.Pow(travel, angularAcceleration);
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * verticalRadius) * distance;
    }

    private ParticleSystem.Particle Particle(Vector2 position, Vector2 size, float rotation, float alpha, uint seed)
    {
        return new ParticleSystem.Particle
        {
            position = position,
            startSize3D = new Vector3(size.x, size.y, 1f),
            rotation3D = new Vector3(0f, 0f, rotation),
            startColor = Tint(alpha),
            startLifetime = 1f,
            remainingLifetime = 1f,
            randomSeed = seed
        };
    }

    private Color Tint(float opacity) => new(particleTint.r, particleTint.g, particleTint.b,
        particleTint.a * intensity * opacity);

    private void BeginFlash()
    {
        // The baked flash texture contains eight rays. Use a single quad for the whole star.
        foreach (var system in canvasParticles.particles) system.Clear(false);
        Emit(glow, Vector2.zero, 0, flashGlow);
        Emit(flash, Vector2.zero, 0, 1);
        EmitBurst(spark, burstSparks);
        EmitBurst(shard, burstShards);
        phase = Phase.Flash;
    }

    private void EmitBurst(ParticleSystem system, int count)
    {
        count = Mathf.Min(count, system.main.maxParticles);
        float speed = system.main.startSpeed.constant * scale;
        for (int i = 0; i < count; i++)
        {
            float angle = (i + 0.5f) * 2f * Mathf.PI / count;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Emit(system, direction * speed * Mathf.Lerp(0.55f, 1f, Mathf.Repeat(i * 0.618f, 1f)),
                angle * Mathf.Rad2Deg, 0.76f);
        }
    }

    private void Emit(ParticleSystem system, Vector2 velocity, float rotation, float alpha)
    {
        float size = system.main.startSizeX.constant * scale;
        system.Emit(new ParticleSystem.EmitParams
        {
            position = Vector3.zero,
            velocity = velocity,
            startSize3D = new Vector3(size, size, 1f),
            rotation3D = new Vector3(0f, 0f, rotation),
            startColor = Tint(alpha),
            applyShapeToPosition = false
        }, 1);
    }
}
