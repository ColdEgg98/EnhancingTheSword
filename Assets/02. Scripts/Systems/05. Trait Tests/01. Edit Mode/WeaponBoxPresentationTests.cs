using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class WeaponBoxPresentationTests
{
    private const string Prefab = "Assets/06. Prefab/Weapon Box Summon Stage.prefab";
    private const string Folder = "Assets/05. Image/Summon/";
    private const BindingFlags Methods = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    private static Assembly Game => AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Assembly-CSharp");

    [Test]
    public void BoxSpritesResolveFromTheHighestAllowedRarity()
    {
        var resolve = Game.GetType("AAResourceManager").GetMethod("BoxSpriteAddress", Methods);
        var type = Game.GetType("ERarity");
        var names = new[] { "CommonBox", "UncommonBox", "RareBox", "UniqueBox", "ChronicleBox", "MythBox" };
        string entries = System.IO.File.ReadAllText("Assets/AddressableAssetsData/AssetGroups/Items.asset");
        for (int index = 0; index < names.Length; index++)
        {
            string actual = (string)resolve.Invoke(null, new[] { Enum.ToObject(type, index) });
            Assert.That(actual, Is.EqualTo(names[index]));
            string asset = Folder + "Boxes/" + actual + ".png";
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(asset), Is.Not.Null);
            string guid = AssetDatabase.AssetPathToGUID(asset);
            Assert.That(entries.Replace("\r\n", "\n"), Does.Contain($"m_GUID: {guid}\n    m_Address: {actual}"));
        }
        Assert.That(resolve.Invoke(null, new[] { Enum.ToObject(type, 6) }), Is.EqualTo("MasterBox"));
    }

    [TestCase(1, 3, 4f / 3f, true)]
    [TestCase(19, 3, 4f / 3f, true)]
    [TestCase(20, 5, 1f, false)]
    [TestCase(21, 5, 1f, false)]
    public void ResultGridChoosesModeByCardCount(int count, int columns, float ratio, bool hasNames)
    {
        var mode = Game.GetType("WeaponBoxGridMode").GetMethod("ForCount", Methods).Invoke(null, new object[] { count });
        var type = mode.GetType();
        Assert.That(type.GetField("Columns", Methods).GetValue(mode), Is.EqualTo(columns));
        Assert.That(type.GetField("HeightRatio", Methods).GetValue(mode), Is.EqualTo(ratio));
        Assert.That(type.GetField("ShowNames", Methods).GetValue(mode), Is.EqualTo(hasNames));
    }

    [Test]
    public void SummonPrefabReferencesSoftMasksAndSeparateShaders()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        Assert.That(prefab, Is.Not.Null);
        var stage = prefab.GetComponent(Game.GetType("WeaponBoxStage"));
        Assert.That(stage, Is.Not.Null);
        var serialized = new SerializedObject(stage);
        foreach (string field in new[] { "floor", "outerRunes", "innerRunes", "seal", "groundGlow", "beamCore",
                     "beamOuter", "streak", "spark", "lightning", "flash", "shockwave", "glowNoise", "chronicleGlowNoise",
                     "beamShader", "additiveShader", "borderShader" })
            Assert.That(serialized.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
        Assert.That(serialized.FindProperty("beamCore").objectReferenceValue.name, Is.EqualTo("T_SummonBeam_SoftCoreMask"));
        Assert.That(serialized.FindProperty("beamOuter").objectReferenceValue.name, Is.EqualTo("T_SummonBeam_SoftOuterMask"));
        var beam = (Shader)serialized.FindProperty("beamShader").objectReferenceValue;
        var glow = (Shader)serialized.FindProperty("borderShader").objectReferenceValue;
        Assert.That(beam, Is.Not.SameAs(glow));
        VerifyShader(beam);
        VerifyShader(glow);
        VerifyShader(glow, "CARD_GLOW_CHRONICLE");
        VerifyShader(glow, "CARD_GLOW_MYTH_FLAME");
        VerifyShader(glow, "CARD_GLOW_MASTER");
        foreach (string file in new[] { "T_Summon_CardGlowNoise.png", "T_Summon_ChronicleFlowNoise.png" })
        {
            var noise = (TextureImporter)AssetImporter.GetAtPath(Folder + file);
            Assert.That(noise.wrapMode, Is.EqualTo(TextureWrapMode.Repeat));
            Assert.That(noise.sRGBTexture, Is.False);
        }
    }


    [Test]
    public void SummonUsesTheSevenPaletteColorsAndTwoPresets()
    {
        var rules = Game.GetType("WeaponBoxPresentation");
        var colors = rules.GetMethod("BeamColor", Methods);
        var special = rules.GetMethod("IsSpecial", Methods);
        var rarity = Game.GetType("ERarity");
        var actual = Enumerable.Range(0, 7).Select(index =>
        {
            var grade = Enum.ToObject(rarity, index);
            Assert.That(special.Invoke(null, new[] { grade }), Is.EqualTo(index >= 3));
            return (Color)colors.Invoke(null, new[] { grade });
        }).ToArray();
        Assert.That(actual[0].b - actual[0].r, Is.LessThan(0.10f));
        Assert.That(actual[1].g, Is.GreaterThan(actual[1].b));
        Assert.That(actual[2].b, Is.GreaterThan(actual[2].g));
        Assert.That(actual[3].b, Is.GreaterThan(actual[3].g));
        Assert.That(actual[4].g, Is.GreaterThan(actual[4].b));
        Assert.That(actual[5].r - actual[5].g, Is.GreaterThan(0.4f));
        Assert.That(actual[6].b, Is.GreaterThan(0.88f));
    }

    [Test]
    public void BorderMeshEmitsOnlyGeometryOutsideTheCard()
    {
        var obj = new GameObject("Card", typeof(RectTransform));
        try
        {
            var rect = (RectTransform)obj.transform;
            rect.sizeDelta = new Vector2(80, 100);
            var glow = obj.AddComponent(Game.GetType("WeaponBoxCardGlow"));
            using var helper = new VertexHelper();
            var populate = glow.GetType().GetMethod("OnPopulateMesh", Methods, null, new[] { typeof(VertexHelper) }, null);
            populate.Invoke(glow, new object[] { helper });
            Assert.That(helper.currentVertCount, Is.GreaterThan(4));
            float lastPhase = 0;
            for (int index = 0; index < helper.currentVertCount; index++)
            {
                var v = new UIVertex();
                helper.PopulateUIVertex(ref v, index);
                Assert.That(Mathf.Abs(v.position.x) >= 39.999f || Mathf.Abs(v.position.y) >= 49.999f, Is.True);
                Assert.That(v.uv1.y, Is.GreaterThanOrEqualTo(lastPhase));
                lastPhase = v.uv1.y;
            }
            Assert.That(lastPhase, Is.EqualTo(1));
        }
        finally { UnityEngine.Object.DestroyImmediate(obj); }
    }

    private static void VerifyShader(Shader shader, string keyword = null)
    {
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
        {
            var material = new Material(shader);
            bool asynchronous = ShaderUtil.allowAsyncCompilation;
            try
            {
                if (keyword != null) material.EnableKeyword(keyword);
                ShaderUtil.allowAsyncCompilation = false;
                ShaderUtil.CompilePass(material, 0);
                Assert.That(ShaderUtil.IsPassCompiled(material, 0), Is.True, shader.name);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = asynchronous;
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
        Assert.That(ShaderUtil.ShaderHasError(shader), Is.False, shader.name);
    }
}
