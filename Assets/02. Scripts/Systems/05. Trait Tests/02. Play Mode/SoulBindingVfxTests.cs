#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using Traits;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class SoulBindingVfxTests
{
    internal const string PrefabPath = "Assets/05. Image/Trait/Soul/VFX_SoulBinding.prefab";
    private const BindingFlags Methods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    [UnityTest]
    public IEnumerator GatherCancelConfirmAndReplayOnCanvas()
    {
        var host = new GameObject("Soul VFX test Canvas", typeof(Canvas), typeof(CanvasScaler));
        var canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640, 480);
        var weapon = new GameObject("Weapon", typeof(RectTransform), typeof(Image));
        var target = (RectTransform)weapon.transform;
        target.SetParent(host.transform, false);
        target.sizeDelta = new Vector2(200, 250);
        target.pivot = new Vector2(0.2f, 0.8f);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        var effect = Object.Instantiate(prefab, target, false);
        var controller = effect.GetComponent("SoulBindingVfxController");
        try
        {
            Assert.That(controller, Is.Not.Null);
            var core = Layer(effect, "Core");
            var spark = Layer(effect, "Spark");
            var flash = Layer(effect, "Flash");
            var particles = new ParticleSystem.Particle[core.main.maxParticles];
            int completed = 0;
            controller.GetType().GetEvent("Completed").AddEventHandler(controller, (System.Action)(() => completed++));

            Call(controller, "Begin", target, 0.5f);
            Call(controller, "SetProgress", 0.15f);
            Call(controller, "Advance", 0f);
            Assert.That(core.particleCount, Is.Zero);
            int lowDensity = spark.particleCount;
            Assert.That(lowDensity, Is.Positive);

            Call(controller, "SetProgress", 0.40f);
            Call(controller, "Advance", 0f);
            Assert.That(core.GetParticles(particles), Is.Positive);
            Vector3 outer = particles[0].position;

            Call(controller, "SetProgress", 0.85f);
            Call(controller, "Advance", 0f);
            core.GetParticles(particles);
            Vector3 inner = particles[0].position;
            Assert.That(inner.magnitude, Is.LessThan(outer.magnitude));
            Assert.That(Vector3.Angle(outer, inner), Is.GreaterThan(15f));
            Assert.That(spark.particleCount, Is.GreaterThan(lowDensity));

            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Vector3.Distance(effect.transform.position, target.TransformPoint(target.rect.center)), Is.LessThan(0.01f));
            AssertCanvasMesh(effect);

            Call(controller, "Cancel");
            Call(controller, "Advance", 0.05f);
            Assert.That(core.GetParticles(particles), Is.Positive);
            Assert.That(particles[0].startColor.a, Is.LessThan(200));
            Assert.That(flash.particleCount, Is.Zero);
            Call(controller, "Advance", 0.3f);
            AssertEmpty(effect);
            Assert.That(completed, Is.Zero);

            Call(controller, "Begin", target, 0.5f);
            Call(controller, "SetProgress", 0.98f);
            Call(controller, "Advance", 0.01f);
            core.GetParticles(particles);
            Vector3 beforeConfirm = particles[0].position;
            Call(controller, "SetProgress", 1f);
            Call(controller, "Confirm");
            Call(controller, "Advance", 0.01f);
            core.GetParticles(particles);
            Vector3 atConfirm = particles[0].position;
            Call(controller, "Advance", 0.01f);
            core.GetParticles(particles);
            Vector3 intoAbsorption = particles[0].position;
            Vector3 holdStep = atConfirm - beforeConfirm;
            Vector3 absorptionStep = intoAbsorption - atConfirm;
            Assert.That(Vector3.Angle(holdStep, absorptionStep), Is.LessThan(8f));
            Assert.That(absorptionStep.magnitude, Is.EqualTo(holdStep.magnitude).Within(holdStep.magnitude * 0.10f));
            Call(controller, "Advance", 0.74f);
            Assert.That(flash.particleCount, Is.Zero);
            Call(controller, "Advance", 0.55f);
            Assert.That(core.particleCount, Is.Zero);
            Assert.That(flash.particleCount, Is.EqualTo(1));
            Assert.That(spark.particleCount, Is.EqualTo(12));

            foreach (var system in effect.GetComponentsInChildren<ParticleSystem>())
                system.Simulate(0.85f, false, false, false);
            Call(controller, "Advance", 0f);
            AssertEmpty(effect);
            Assert.That(completed, Is.EqualTo(1));

            Call(controller, "PlayPreview", target);
            Call(controller, "Advance", 0.5f);
            Assert.That(core.particleCount, Is.Positive);
            effect.SetActive(false);
            AssertEmpty(effect);
            effect.SetActive(true);
            Assert.That(flash.particleCount, Is.Zero);
        }
        finally { Object.DestroyImmediate(host); }
    }

    [UnityTest]
    public IEnumerator CameraAndWorldCanvasesBakeAtDifferentAspectRatios()
    {
        var camera = new GameObject("Soul VFX test camera", typeof(Camera)).GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10);
        camera.orthographic = true;
        camera.orthographicSize = 3;
        camera.backgroundColor = Color.black;
        camera.clearFlags = CameraClearFlags.SolidColor;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        try
        {
            foreach (var mode in new[] { RenderMode.ScreenSpaceCamera, RenderMode.WorldSpace })
            {
                var surface = new GameObject("Soul VFX test Canvas", typeof(Canvas), typeof(CanvasScaler));
                var portrait = mode == RenderMode.ScreenSpaceCamera;
                var frame = new RenderTexture(portrait ? 450 : 480, portrait ? 800 : 270, 24);
                try
                {
                    camera.targetTexture = frame;
                    var canvas = surface.GetComponent<Canvas>();
                    canvas.renderMode = mode;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 8f;
                    canvas.sortingOrder = 17;
                    var scaler = surface.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1080, 1920);
                    if (!portrait)
                    {
                        surface.transform.localScale = Vector3.one * 0.012f;
                        surface.transform.rotation = Quaternion.Euler(0, 12, 0);
                    }
                    var target = new GameObject("Weapon", typeof(RectTransform)).GetComponent<RectTransform>();
                    target.SetParent(surface.transform, false);
                    target.sizeDelta = portrait ? new Vector2(650, 650) : new Vector2(200, 240);
                    var effect = Object.Instantiate(prefab, target, false);
                    var controller = effect.GetComponent("SoulBindingVfxController");
                    Call(controller, "Begin", target, 0.5f);
                    Call(controller, "SetProgress", 1f);
                    Call(controller, "Confirm");
                    Call(controller, "Advance", 0f);
                    Call(controller, "Advance", 0.52f);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    AssertCanvasMesh(effect);
                    Assert.That(effect.GetComponentInParent<Canvas>().sortingOrder, Is.EqualTo(17));
                    camera.Render();
                    AssertDrawn(frame);
                    if (portrait)
                    {
                        var core = Layer(effect, "Core");
                        var trail = Layer(effect, "Trail");
                        Assert.That(trail.particleCount, Is.EqualTo(core.particleCount * 4));
                        var trailTexture = trail.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture;
                        Mesh trailMesh = null;
                        foreach (var graphic in effect.GetComponentsInChildren<Graphic>())
                        {
                            if (graphic.gameObject == effect) continue;
                            if (graphic.canvasRenderer.GetMaterial()?.mainTexture == trailTexture)
                                trailMesh = graphic.canvasRenderer.GetMesh();
                            else
                                graphic.enabled = false;
                        }
                        Assert.That(trailMesh, Is.Not.Null);
                        AssertRotatedQuads(trailMesh);
                        yield return null;
                        camera.Render();
                        AssertDrawn(frame, minimumPixels: 600);
                    }
                }
                finally
                {
                    camera.targetTexture = null;
                    Object.DestroyImmediate(surface);
                    Object.DestroyImmediate(frame);
                }
            }
        }
        finally { Object.DestroyImmediate(camera.gameObject); }
    }

    private static void AssertRotatedQuads(Mesh mesh)
    {
        var vertices = mesh.vertices;
        for (int i = 0; i + 3 < vertices.Length; i += 4)
        {
            float min = Mathf.Min(Mathf.Min(vertices[i].x, vertices[i + 1].x),
                Mathf.Min(vertices[i + 2].x, vertices[i + 3].x));
            float max = Mathf.Max(Mathf.Max(vertices[i].x, vertices[i + 1].x),
                Mathf.Max(vertices[i + 2].x, vertices[i + 3].x));
            for (int j = i; j < i + 4; j++)
                if (vertices[j].x > min + 0.5f && vertices[j].x < max - 0.5f) return;
        }
        Assert.Fail("The ribbon segments did not visibly rotate along the spiral.");
    }

    private static void AssertDrawn(RenderTexture frame, int minimumPixels = 1)
    {
        var previous = RenderTexture.active;
        var pixels = new Texture2D(frame.width, frame.height, TextureFormat.RGBA32, false);
        try
        {
            RenderTexture.active = frame;
            pixels.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
            int litPixels = 0;
            foreach (var pixel in pixels.GetPixels32())
                if (pixel.b > 45 && pixel.b > pixel.g + 8) litPixels++;
            Assert.That(litPixels, Is.GreaterThanOrEqualTo(minimumPixels),
                "The violet particles did not cover enough pixels on the rendered Canvas.");
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(pixels);
        }
    }

    private static void AssertCanvasMesh(GameObject effect)
    {
        bool baked = false;
        foreach (var graphic in effect.GetComponentsInChildren<Graphic>())
        {
            Assert.That(graphic.raycastTarget, Is.False, graphic.name);
            if (graphic.canvasRenderer.GetMesh() is Mesh mesh && mesh.vertexCount > 0) baked = true;
        }
        Assert.That(baked, Is.True, "UIParticle did not submit a Canvas mesh.");
    }

    private static ParticleSystem Layer(GameObject effect, string layer)
        => effect.transform.Find("PS_" + layer).GetComponent<ParticleSystem>();

    private static void AssertEmpty(GameObject effect)
    {
        foreach (var system in effect.GetComponentsInChildren<ParticleSystem>(true))
            Assert.That(system.particleCount, Is.Zero, system.name);
    }

    private static void Call(Component controller, string method, params object[] arguments)
        => controller.GetType().GetMethod(method, Methods).Invoke(controller, arguments);
}

public class SoulBindingViewTests : TraitGameFixture
{
    [UnityTest]
    public IEnumerator WeaponChangeAndUiClosureClearHoldAndSuccessfulBindingRevealsTheName()
    {
        var definition = new TraitDefinition
        {
            Id = "binding", Name = "Binding", Category = "영혼", MaxRank = 1,
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.SoulBinding, Amount = 1 } }
        };
        Call(Service, "SetCatalog", new TraitCatalog(new[] { definition }, 100));
        LoadAndFund();
        var edit = Edit();
        Assert.That(edit.TryInvest("binding", Progress), Is.True);
        Assert.That(Apply(edit), Is.True);

        var weapons = (IList)Field(Field(Game, "currentData"), "myWeapons");
        var prototype = System.Activator.CreateInstance(Type("Weapon"));
        var first = Call(prototype, "CreateOwned", "soul-first");
        var second = Call(prototype, "CreateOwned", "soul-second");
        weapons.Add(first);
        weapons.Add(second);
        var selection = Field(Game, "currentWeapon");
        SetProperty(selection, "Value", first);

        var host = new GameObject("Soul view test", typeof(Canvas), typeof(EventSystem));
        var events = host.GetComponent<EventSystem>();
        var inputModule = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem", true);
        host.AddComponent(inputModule);
        var image = new GameObject("Weapon image", typeof(RectTransform), typeof(Image));
        image.transform.SetParent(host.transform, false);
        ((RectTransform)image.transform).sizeDelta = new Vector2(200f, 200f);
        var label = new GameObject("Name", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(host.transform, false);
        var sceneObject = new GameObject("Scene handler");
        sceneObject.transform.SetParent(host.transform, false);
        sceneObject.SetActive(false);
        var scene = sceneObject.AddComponent(Type("SceneHandler"));
        var view = image.AddComponent(Type("SoulWeaponView"));
        SetField(scene, "soulWeaponView", view);
        SetField(scene, "weaponNameText", label);
        System.Action reveal = () => Call(scene, "UpdateWeaponName", second);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SoulBindingVfxTests.PrefabPath);
        Call(view, "Initialize", prefab, TMP_Settings.defaultFontAsset, reveal);

        try
        {
            yield return null;
            Assert.That(events.currentInputModule, Is.Not.Null);
            var down = new PointerEventData(events) { button = PointerEventData.InputButton.Left, pointerId = 1 };
            Call(view, "OnPointerDown", down);
            var effect = (Component)Field(view, "bindingVfx");
            Assert.That(Property(effect, "IsHolding"), Is.True);
            SetProperty(selection, "Value", second);
            Call(view, "Update");
            Assert.That(Property(effect, "IsHolding"), Is.False);
            Assert.That(Field(view, "pointer"), Is.Null);

            Call(view, "OnPointerDown", down);
            image.SetActive(false);
            Assert.That(Property(effect, "IsHolding"), Is.False);
            Assert.That(Field(view, "pointer"), Is.Null);
            image.SetActive(true);

            Call(view, "OnPointerDown", down);
            SetField(view, "pressedAt", Time.unscaledTime - 0.5f);
            Call(view, "Update");
            Assert.That(((SoulWeaponState)Field(Field(Game, "currentData"), "soulWeapon")).IsBound("soul-second"), Is.True);
            Assert.That(Call(view, "IsPresentingBinding", second), Is.True);
            reveal();
            Assert.That(label.text, Does.Not.Contain("[영혼의]"));

            var flash = effect.transform.Find("PS_Flash").GetComponent<ParticleSystem>();
            var trail = effect.transform.Find("PS_Trail").GetComponent<ParticleSystem>();
            yield return new WaitForSecondsRealtime(0.60f);
            Assert.That(flash.particleCount, Is.Zero);
            Assert.That(trail.particleCount, Is.Positive);
            bool sawFlash = false;
            float deadline = Time.realtimeSinceStartup + 2.5f;
            while ((bool)Call(view, "IsPresentingBinding", second) && Time.realtimeSinceStartup < deadline)
            {
                sawFlash |= flash.particleCount > 0;
                yield return null;
            }
            Assert.That(sawFlash, Is.True);
            Assert.That(Call(view, "IsPresentingBinding", second), Is.False);
            Assert.That(label.text, Does.Contain("[영혼의]"));
        }
        finally { Object.DestroyImmediate(host); }
    }
}
#endif
