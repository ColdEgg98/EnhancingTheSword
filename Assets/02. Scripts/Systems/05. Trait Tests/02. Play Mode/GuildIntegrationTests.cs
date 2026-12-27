using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class GuildIntegrationTests : TraitGameFixture
{
    GameObject host;
    Component menu;
    object Data => Field(Game, "currentData");
    object Guild => Field(Data, "guild");
    object Run => Field(Data, "expedition");

    [SetUp]
    public void Prepare()
    {
        var loader = new GameObject("Data loader");
        loader.SetActive(false);
        try
        {
            var handler = loader.AddComponent(Type("LoadingHandler"));
            Call(handler, "LoadWeapons", Resources.Load<TextAsset>("Data/WeaponsData").text);
            Call(handler, "Loaditems", Resources.Load<TextAsset>("Data/ItemData").text);
            Call(handler,"SetGameManagerDatas");
        }
        finally { Object.DestroyImmediate(loader); }
        Call(Service,"SetCatalog",Catalog());
        Assert.IsTrue(LoadSlot());
        SetField(Field(Data,"previewData"),"isUsed",true);
        Gold.Value = 2000000;
        host = new GameObject("Guild test",typeof(RectTransform),typeof(GridLayoutGroup));
        menu = host.AddComponent(Type("Expedition.GuildMenu"));
    }

    [TearDown]
    public void Cleanup() { if (host) Object.DestroyImmediate(host); }

    bool Buy(bool daily,int count)
    {
        var service=Field(Game,"weaponBoxes");
        var req=Call(service,"Prepare",(object)null);
        SetField(req,"Equipment",true);
        SetField(req,"Daily",daily);
        return (bool)Call(service,"TryOpen",req,count,null,null);
    }

    [UnityTest]
    public IEnumerator EquipmentUsesWeaponBoxStageAndSkip()
    {
        var canvas = new GameObject("Shop",typeof(RectTransform),typeof(Canvas));
        canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        try
        {
            var boxes = canvas.AddComponent(Type("WeaponBoxView"));
#if UNITY_EDITOR
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/Weapon Box Summon Stage.prefab");
            Call(boxes,"ConfigureStage",prefab.GetComponent(Type("WeaponBoxStage")));
#endif
            Call(boxes,"Initialize",Game,canvas.transform,TMPro.TMP_Settings.defaultFontAsset,(System.Action)(()=>{}),null);
            Call(boxes,"OpenEquipment",false);
            ((Button)Field(boxes,"increment")).onClick.Invoke();
            ((Button)Field(boxes,"use")).onClick.Invoke();
            Assert.AreEqual("Summoning",Field(boxes,"stage").ToString());
            yield return null;
            canvas.GetComponentsInChildren<Button>().First(b=>b.name=="SKIP").onClick.Invoke();
            Assert.AreEqual("Results",Field(boxes,"stage").ToString());
            Assert.AreEqual(2,((int[])Field(Guild,"owned")).Sum());
            Assert.AreEqual(1950000,Gold.Value);
            canvas.GetComponentsInChildren<Button>().First(b=>b.name=="확인").onClick.Invoke();
            Assert.AreEqual(false,Property(boxes,"IsOpen"));
        }
        finally { Object.DestroyImmediate(canvas); }
    }

    [UnityTest]
    public IEnumerator ShopListOffersBothEquipmentProducts()
    {
        var canvas = new GameObject("Main shop",typeof(RectTransform),typeof(Canvas));
        canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        try
        {
            var list=new GameObject("Products",typeof(RectTransform),typeof(VerticalLayoutGroup));
            list.transform.SetParent(canvas.transform,false);
            var shop=canvas.AddComponent(Type("GuildShop"));
            Call(shop,"Initialize",Game,(RectTransform)list.transform);
            Assert.AreEqual(2,list.transform.childCount);
            var boxes=Field(shop,"boxes");
            list.transform.Find("Daily Equipment").GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(true,Field(Field(boxes,"request"),"Daily"));
            Call(boxes,"Close");
            list.transform.Find("Equipment Boxes").GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(false,Field(Field(boxes,"request"),"Daily"));
            Call(boxes,"Close");
            yield return null;
        }
        finally { Object.DestroyImmediate(canvas); }
    }

    [UnityTest]
    public IEnumerator EquipmentGridSelectFuseEquipAndRemove()
    {
        var stock=(int[])Field(Guild,"owned");
        stock[7]=5;
        stock[8]=1;
        stock[9]=3;
        stock[10]=2;
        stock[11]=1;
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Call(menu,"Show",1,1,0);
        Press("장비 레어");
        if (System.Environment.GetCommandLineArgs().Contains("-guildPreview"))
            yield return Capture("선택");
        Press("합성");
        Assert.AreEqual(0,((int[])Field(Guild,"owned"))[9]);
        Assert.AreEqual(3,((int[])Field(Guild,"owned"))[10]);
        Press("장비 유니크");
        Press("장착");
        Assert.AreEqual(4,((int[])Field(Guild,"worn"))[1]);
        Call(menu,"Show",1,1,0);
        Press("해제");
        Assert.AreEqual(0,((int[])Field(Guild,"worn"))[1]);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator BossHudAndStageSelectorStayOutsideRewards()
    {
        SetField(Guild,"unlocked",2);
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Press("숲길 · 변경");
        Press("3   고블린 기수");
        var battle=Field(menu,"battle");
        Assert.AreEqual(2,Property(battle,"LevelIndex"));
        Call(battle,"Disconnect");
        SetField(Run,"wave",((System.Array)Field(Run,"waves")).Length-1);
        Call(Run,"EnterWave",false);
        Call(battle,"Connect");
        Call(Run,"Advance", (int)Field(Run,"entrance"));
        yield return null;
        Assert.IsTrue((bool)Property(battle,"BossVisible"));
        Assert.IsFalse((bool)Field(battle,"Transitioning"));
        var root=(GameObject)Field(menu,"overlay");
        Assert.IsFalse(root.GetComponentsInChildren<Button>().Any(b=>b.name=="3   고블린 기수"));
        Assert.IsFalse(root.GetComponentsInChildren<Text>().Any(label=>label.text.Contains("돌파") && label.text.Contains("회")));
        if(System.Environment.GetCommandLineArgs().Contains("-guildPreview"))
            yield return Capture("강적");
        Press("복귀");
        yield return null;
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator FirstAllyContactHasItsOwnSoundChannel()
    {
        var sound=Owner.AddComponent(Type("SoundManager"));
        SetField(sound,"soundList",UnityEditor.AssetDatabase.LoadAssetAtPath<Object>("Assets/08. Sound/SoundLibrary.asset"));
        Call(sound,"Init");
        SetField(Game,"soundManager",sound);
        SetField(Guild,"levels",new[]{1});
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        var battle=Field(menu,"battle");
        // The batch editor has no focused game window. Exercise both focus callbacks.
        Call(battle,"OnApplicationFocus",false);
        ((System.Delegate)Field(Run,"SupportHit")).DynamicInvoke(0,5d);
        Assert.AreNotEqual(Time.frameCount,Field(battle,"impactFrame"));
        Call(battle,"OnApplicationFocus",true);
        SetField(battle,"catchingUp",true);
        SetField(battle,"firstImpact",true);
        SetField(battle,"nextImpact",Time.unscaledTime+1);
        ((System.Delegate)Field(Run,"SupportHit")).DynamicInvoke(0,5d);
        var source=(AudioSource)Field(battle,"impactAudio");
        Assert.IsNotNull(source,$"audible={Property(battle,"Audible")}");
        Assert.IsNotNull(source.clip);
        Assert.AreEqual(Time.frameCount,Field(battle,"impactFrame"));
        Press("장비");
        Assert.IsFalse(source.isPlaying);
        Press("복귀");
        yield return null;
    }
#endif

    [UnityTest]
    public IEnumerator RangeAndStaggerControlTheAttackClock()
    {
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        var hero=Field(Run,"hero");
        var enemy=((System.Array)Property(Run,"Members")).GetValue(0);
        SetField(hero,"x",-600);
        SetField(hero,"range",500);
        SetField(enemy,"x",1200);
        SetField(enemy,"range",500);
        Call(hero,"Ready",1);
        Call(enemy,"Ready",1);
        Call(Run,"Advance",10);
        Assert.AreEqual(-1,Field(hero,"age"));
        Assert.Greater((int)Field(hero,"x"),-600);
        SetField(hero,"x",700);
        SetField(enemy,"x",1100);
        SetField(Field(hero,"stats"),"criticalChance",1f);
        SetField(hero,"contact",1);
        Call(Run,"Advance",1);
        Assert.Greater((int)Field(enemy,"x"),1100);
        Assert.Greater((int)Field(enemy,"stagger"),0);
        Assert.AreEqual(-1,Field(enemy,"age"));
        Press("복귀");
        yield return null;
    }

    [Test]
    public void MultipleEquipmentBoxesCommitOnce()
    {
        Assert.IsTrue(Buy(false,30));
        Assert.AreEqual(1250000,Gold.Value);
        Assert.AreEqual(30,((int[])Field(Guild,"owned")).Sum());
        Assert.IsFalse(Buy(false,31));
        Assert.IsTrue(Buy(true,1));
        Assert.IsFalse(Buy(true,1));
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(1249000,Gold.Value);
        Assert.AreEqual(31,((int[])Field(Guild,"owned")).Sum());
    }

    void Press(string title)
    {
        var root = (GameObject)Field(menu,"overlay");
        var button = root.GetComponentsInChildren<Button>().First(b=>b.name==title && b.interactable);
        button.onClick.Invoke();
    }

    [UnityTest]
    public IEnumerator RewardConfirmationOnlyCollectsDisplayedEarnings()
    {
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        SetField(Run,"pending",750L);
        SetField(Run,"storedTicks",800);
        Press("보상 상자");
        SetField(Run,"pending",825L);
        SetField(Run,"storedTicks",900);
        Press("수령");
        Assert.AreEqual(2000750,Gold.Value);
        Assert.AreEqual(75L,Field(Run,"pending"));
        Assert.AreEqual(100,Field(Run,"storedTicks"));
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator OpenBuyEquipTrainCollectReload()
    {
        SetField(Data,"enhanceCount",10);
        var weapons = (IList)Field(Data,"myWeapons");
        var catalog = (IDictionary)Field(Game,"allOfWeaponDictionary");
        var sword = Call(catalog[20],"CreateOwned",(object)null);
        weapons.Add(sword);
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Assert.IsNotNull(Run);
        Assert.IsTrue(Buy(true,1));
        Assert.AreEqual(1999000, Gold.Value);
        Assert.AreEqual(1,((int[])Field(Guild,"owned")).Sum());
        Press("장비");
        if (System.Environment.GetCommandLineArgs().Contains("-guildPreview"))
            yield return Capture("장비","전투","단원");
        Press("장비");
        var overview = (GameObject)Field(menu,"overlay");
        var labels = overview.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
        foreach (var key in new[] {"장비 관리","최대 HP","방어력","강인함","사정거리","공격력","공격 속도","치명타 확률","치명타 피해"})
            CollectionAssert.Contains(labels, key);
        Assert.AreEqual(5, overview.GetComponentsInChildren<Image>().Count(i => i.name == "SlotPaper"));
        Press("무기");
        var grid=((GameObject)Field(menu,"overlay")).GetComponentsInChildren<Button>();
        grid.First(b=>b.name.StartsWith("장비 ")).onClick.Invoke();
        Press("장착");
        Assert.AreEqual(Property(sword,"InstanceId"),Field(Guild,"sword"));
        Press("단원");
        Press("고용\n1,000,000 G");
        Press("훈련\n10,000 G");
        Assert.AreEqual(989000,Gold.Value);
        Assert.AreEqual(2,((int[])Field(Guild,"levels"))[0]);
        Assert.AreEqual(1,((System.Array)Field(Run,"allies")).Length);
        Press("전투");
        long beforeClaim=(long)Field(Run,"earned");
        SetField(Run,"pending",123L);
        Press("보상 상자");
        Press("취소");
        Assert.AreEqual(989000,Gold.Value);
        Assert.AreEqual(123L,Field(Run,"pending"));
        Press("보상 상자");
        Press("수령");
        Assert.AreEqual(989123,Gold.Value);
        Assert.AreEqual(0L,Field(Run,"pending"));
        Press("복귀");
        yield return null;
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(989123,Gold.Value);
        Assert.AreEqual(Property(sword,"InstanceId"),Field(Guild,"sword"));
        // Loading settles real elapsed time, which may include another kill.
        Assert.AreEqual((long)Field(Run,"earned")-beforeClaim,Field(Run,"pending"));
        Assert.AreEqual(2,((int[])Field(Guild,"levels"))[0]);
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Press("복귀");
        yield return null;
    }

    IEnumerator Capture(params string[] screens)
    {
            var c = ((GameObject)Field(menu,"overlay")).GetComponent<Canvas>();
            var camera = ((GameObject)Field(menu,"world")).GetComponentInChildren<Camera>();
            var rt = new RenderTexture(720,1280,24);
            camera.targetTexture=rt;
            c.renderMode=RenderMode.ScreenSpaceCamera;
            c.worldCamera=camera;
            c.planeDistance=1;
            var sheet=(RectTransform)Field(menu,"sheet");
            sheet.localScale=Vector3.one;
            sheet.anchoredPosition=Vector2.zero;
            foreach (string screen in screens)
            {
                if (screen != "편성" && screen != "선택" && screen != "강적") Press(screen);
                yield return null;
                yield return null;
                var last=RenderTexture.active;
                RenderTexture.active=rt;
                var shot=new Texture2D(720,1280,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,720,1280),0,0);
                System.IO.File.WriteAllBytes("Guild-"+screen+".png",shot.EncodeToPNG());
                Object.Destroy(shot);
                RenderTexture.active=last;
            }
            c.renderMode=RenderMode.ScreenSpaceOverlay;
            camera.targetTexture=null;
            rt.Release();
            Object.Destroy(rt);
    }

    [UnityTest]
    public IEnumerator PartyTickAndBulkSettlementAgree()
    {
        SetField(Guild,"levels",new[]{1,5,9,10});
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Assert.AreEqual(4,((System.Array)Field(Run,"allies")).Length);
        if (System.Environment.GetCommandLineArgs().Contains("-guildPreview"))
            yield return Capture("편성");
        var method = Run.GetType().GetMethod("Advance");
        var load = Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        string json = System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
        object Clone()=>Field(load.Invoke(null,new object[]{json}),"expedition");
        var fast=Clone();
        var step=Clone();
        method.Invoke(fast,new object[]{14400});
        object[] tick = {1};
        for(int i=0;i<14400;i++) method.Invoke(step,tick);
        foreach(string name in new[]{"pending","wave","seed","phase","clears","front","storedTicks"})
            Assert.AreEqual(Field(step,name),Field(fast,name),name);
        Assert.Greater((long)Field(fast,"pending"),0);
        long start=(long)Field(fast,"utc");
        Call(fast,"Settle",start+System.TimeSpan.TicksPerHour*12);
        Assert.AreEqual(8*3600*60,Field(fast,"storedTicks"));
        long full=(long)Field(fast,"pending");
        Call(fast,"Settle",start+System.TimeSpan.TicksPerHour*13);
        Assert.AreEqual(full,Field(fast,"pending"));
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator FailedPurchasesAndTrainingRollBack()
    {
        SetField(Data,"enhanceCount",10);
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        ReplaceSaveWriter((_,__)=>throw new System.IO.IOException("guild-test"));
        var failure=new System.Text.RegularExpressions.Regex("저장 실패: guild-test");
        LogAssert.Expect(LogType.Error,failure);
        Assert.IsFalse(Buy(true,1));
        Assert.AreEqual(0,((int[])Field(Guild,"owned")).Sum());
        Assert.AreEqual(2000000,Gold.Value);
        Press("단원");
        LogAssert.Expect(LogType.Error,failure);
        Press("고용\n1,000,000 G");
        Assert.AreEqual(0,((int[])Field(Guild,"levels")).Length);
        Assert.AreEqual(0,((System.Array)Field(Run,"allies")).Length);
        Assert.AreEqual(2000000,Gold.Value);
        Press("전투");
        SetField(Run,"pending",333L);
        LogAssert.Expect(LogType.Error,failure);
        Press("보상 상자");
        Press("수령");
        Assert.AreEqual(333L,Field(Run,"pending"));
        Assert.AreEqual(2000000,Gold.Value);
        ReplaceSaveWriter(Write);
        Press("복귀");
        yield return null;
    }

    [Test]
    public void PityAndEquippedPromotion()
    {
        for(int i=0;i<9;i++) Assert.AreEqual(1,Call(Guild,"Draw",false,1,0));
        Assert.AreEqual(3,Call(Guild,"Draw",false,1,0));
        ((int[])Field(Guild,"worn"))[1]=1;
        Call(Guild,"Fuse",1,1);
        Assert.AreEqual(2,((int[])Field(Guild,"worn"))[1]);
        Assert.AreEqual(6,Call(Guild,"Count",1,1));
        Assert.AreEqual(1,Call(Guild,"Count",1,2));
        Assert.AreEqual(false,Call(Guild,"CanFuse",1,7));
    }
}
