using Coffee.UIExtensions;
using UnityEngine;

[RequireComponent(typeof(UIParticle), typeof(ParticleSystem))]
public sealed class SoulBindingVfx : MonoBehaviour
{
    [SerializeField] private Material coreMaterial, trailMaterial, sparkMaterial, shardMaterial, glowMaterial, flashMaterial;
    public Material GlowMaterial => glowMaterial;
    private ParticleSystem core, sparks, shards, glow, flash;
    private UIParticle canvasParticles;
    private float elapsed;
    private int emitted;
    private bool burst;

    private void Awake()
    {
        canvasParticles = GetComponent<UIParticle>();
        canvasParticles.scale3D = Vector3.one;
        core = Configure(GetComponent<ParticleSystem>(), coreMaterial);
        sparks = Layer("Spark", sparkMaterial);
        shards = Layer("Shard", shardMaterial);
        glow = Layer("Glow", glowMaterial);
        flash = Layer("Flash", flashMaterial);
        var trails = core.trails;
        trails.enabled = true;
        trails.lifetime = 0.12f;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.4f);
        trails.minVertexDistance = 2f;
        trails.dieWithParticles = true;
        core.GetComponent<ParticleSystemRenderer>().trailMaterial = trailMaterial;
        canvasParticles.RefreshParticles();
        canvasParticles.Play();
    }

    private ParticleSystem Layer(string layerName, Material material)
    {
        var layer = new GameObject(layerName, typeof(ParticleSystem));
        layer.layer = gameObject.layer;
        layer.transform.SetParent(transform, false);
        return Configure(layer.GetComponent<ParticleSystem>(), material);
    }

    private static ParticleSystem Configure(ParticleSystem system, Material material)
    {
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.loop = false;
        main.duration = 1.2f;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startSpeed = 0;
        main.startLifetime = 1;
        main.startSize = 1;
        main.gravityModifier = 0;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        return system;
    }

    private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life, float rotation)
    {
        var particle = new ParticleSystem.EmitParams
        {
            position = position, velocity = velocity, startSize = size, startLifetime = life,
            startColor = Color.white, rotation = rotation, applyShapeToPosition = false
        };
        system.Emit(particle, 1);
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        const float gathering = 0.70f;
        // Fixed emission times keep spiral density independent of the device frame rate.
        while (emitted < 42 && emitted * gathering / 42f <= elapsed)
        {
            float birth = emitted * gathering / 42f;
            float remaining = gathering - birth;
            float angle = emitted * Mathf.PI * 2f / 3f + birth * 10f;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tangent = new(-direction.y, direction.x);
            Emit(core, direction * 110f, Vector3.zero, 12, remaining, 0);
            if (emitted % 3 == 0)
                Emit(sparks, direction * 85f, -direction * 88f + tangent * 24f, 9, remaining, emitted * 11f);
            if (emitted % 7 == 0)
                Emit(shards, direction * 103f, -direction * 100f, 15, remaining, emitted * 17f);
            emitted++;
        }

        int count = core.GetParticles(spiralParticles);
        for (int i = 0; i < count; i++)
        {
            var p = spiralParticles[i];
            float fraction = Mathf.Clamp01(p.remainingLifetime / p.startLifetime);
            float angle = Mathf.Atan2(p.position.y, p.position.x) + 9f * Time.unscaledDeltaTime;
            p.position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (110f * fraction);
            p.startSize = 6f + 12f * fraction;
            spiralParticles[i] = p;
        }
        core.SetParticles(spiralParticles, count);

        if (!burst && elapsed >= gathering)
        {
            burst = true;
            Emit(glow, Vector3.zero, Vector3.zero, 110, 0.26f, 0);
            Emit(flash, Vector3.zero, Vector3.zero, 155, 0.14f, 0);
        }
        if (elapsed >= 1.05f) Destroy(gameObject);
    }

    private readonly ParticleSystem.Particle[] spiralParticles = new ParticleSystem.Particle[64];
}
