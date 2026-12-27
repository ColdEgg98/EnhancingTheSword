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
    IList Items => (IList)Field(Guild,"items");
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
            Assert.AreEqual(2,Items.Count);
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
        Call(Guild,"Grant",301);
        Call(Guild,"Grant",301);
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        Call(menu,"Show",1,1,0);
        Assert.IsTrue((bool)Call(Guild,"Attempt",1L,2L,0d));
        Assert.AreEqual(1,Call(Guild,"Count",1,3));
        Assert.AreEqual(1,Field(Items[0],"fusion"));
        Call(menu,"Show",1,1,0);
        Press("장착");
        Assert.AreEqual(3,Call(Guild,"RankAt",1));
        Call(menu,"Show",1,1,0);
        Press("해제");
        Assert.AreEqual(0,Call(Guild,"RankAt",1));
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
        Assert.AreEqual(30,Items.Count);
        Assert.IsFalse(Buy(false,31));
        Assert.IsTrue(Buy(true,1));
        Assert.IsFalse(Buy(true,1));
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(1249000,Gold.Value);
        Assert.AreEqual(31,Items.Count);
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
        var baseStats = Field(Field(Run,"hero"),"stats");
        Assert.AreEqual(1.5d,Field(baseStats,"criticalDamage"));
        Assert.AreEqual(1000d,Field(baseStats,"maxHP"));
        Assert.AreEqual(.5d,Field(baseStats,"attackSpeed"));
        Assert.AreEqual(100d,Field(baseStats,"attackPower"));
        Assert.IsTrue(Buy(true,1));
        Assert.AreEqual(1999000, Gold.Value);
        Assert.AreEqual(1,Items.Count);
        Press("장비");
        int part = (int)Field(Items[0],"definitionId") % 10;
        Call(menu,"Show",1,part,0);
        Press("장착");
        Press("잠금");
        Assert.AreEqual(1L,((long[])Field(Guild,"equipped"))[part]);
        Press("해제");
        Assert.AreEqual(0L,((long[])Field(Guild,"equipped"))[part]);
        Press("장착");
        Press("목록");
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
        Assert.AreEqual(1,Items.Count);
        Assert.AreEqual(true,Field(Items[0],"locked"));
        Assert.AreEqual(1L,((long[])Field(Guild,"equipped"))[part]);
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
                bool preview = screen.StartsWith("Growth-") || screen.StartsWith("Combat-") || screen.StartsWith("Hero-") || screen.StartsWith("Sword-") || screen.StartsWith("Artist-");
                if (!preview && screen != "선택" && screen != "강적" && screen != "편성") Press(screen);
                yield return null;
                yield return null;
                var last=RenderTexture.active;
                RenderTexture.active=rt;
                var shot=new Texture2D(720,1280,TextureFormat.RGB24,false);
                shot.ReadPixels(new Rect(0,0,720,1280),0,0);
                System.IO.File.WriteAllBytes((preview ? "tasks/" : "")+"Guild-"+screen+".png",shot.EncodeToPNG());
                Object.Destroy(shot);
                RenderTexture.active=last;
            }
            c.renderMode=RenderMode.ScreenSpaceOverlay;
            camera.targetTexture=null;
            rt.Release();
            Object.Destroy(rt);
            Call(menu,"Fit");
    }

    [UnityTest]
    public IEnumerator PartyTickAndBulkSettlementAgree()
    {
        Wear(710,Pack(5),Pack(34),Pack(36),Pack(29),Pack(32));
        Wear(713,Pack(24),Pack(26),Pack(38),Pack(34),Pack(23));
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
        var split=Clone();
        Assert.IsNotNull(Field(Field(Field(step,"hero"),"stats"),"bonuses"));
        method.Invoke(fast,new object[]{14400});
        object[] tick = {1};
        for(int i=0;i<14400;i++) method.Invoke(step,tick);
        foreach(string name in new[]{"pending","wave","seed","phase","combatTicks","clears","front","storedTicks"})
            Assert.AreEqual(Field(step,name),Field(fast,name),name);
        var fastHero = Field(Field(fast,"hero"),"stats");
        var slowHero = Field(Field(step,"hero"),"stats");
        Assert.AreEqual(Property(slowHero,"CurrentHP"),Property(fastHero,"CurrentHP"));
        Assert.Greater((long)Field(fast,"pending"),0);
        long start=(long)Field(fast,"utc");
        Call(fast,"Settle",start+System.TimeSpan.TicksPerHour*12);
        Assert.AreEqual(8*3600*60,Field(fast,"storedTicks"));
        // Start from the same saved instant. Cross a real save/load boundary mid-settlement.
        long splitStart=(long)Field(split,"utc");
        Call(split,"Settle",splitStart + 3*System.TimeSpan.TicksPerHour);
        var originalRun=Run;
        SetField(Data,"expedition",split);
        try
        {
            Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
            json = System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
            split=Clone();
        }
        finally { SetField(Data,"expedition",originalRun); }
        Call(split,"Settle",splitStart + 8*System.TimeSpan.TicksPerHour);
        foreach(string name in new[]{"pending","earned","wave","seed","phase","combatTicks","clears","front","storedTicks","played","elapsed","remaining"})
            Assert.AreEqual(Field(fast,name),Field(split,name),name);
        var splitHero=Field(split,"hero");
        foreach(string name in new[]{"age","strike","cooldown","carry","attacked"})
            Assert.AreEqual(Field(Field(fast,"hero"),name),Field(splitHero,name),name);
        Assert.AreEqual(HP(fastHero),HP(Field(splitHero,"stats")));
        var drops=(IDictionary)Field(fast,"drops");
        var splitDrops=(IDictionary)Field(split,"drops");
        Assert.AreEqual(drops.Count,splitDrops.Count);
        foreach(var key in drops.Keys) Assert.AreEqual(drops[key],splitDrops[key]);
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
        Assert.AreEqual(0,Items.Count);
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
        Call(Guild,"Equip",1L);
        Call(Guild,"SetLocked",2L,true);
        var copy = Call(Guild,"Copy");
        Assert.AreEqual(false,Call(copy,"Eligible",Call(copy,"Item",1L),Call(copy,"Item",2L)));
        Assert.AreEqual(true,Call(copy,"Attempt",1L,3L,0d));
        Assert.AreEqual(1,Call(Guild,"RankAt",1));
        Assert.AreEqual(2,Call(copy,"RankAt",1));
        Assert.AreEqual(1L,((long[])Field(copy,"equipped"))[1]);
        Assert.AreEqual(7,Call(copy,"Count",1,1));
        Assert.AreEqual(1,Call(copy,"Count",1,2));
        Assert.AreEqual(2L,Field(((IList)Field(copy,"items"))[1],"uid"));
        Assert.AreEqual(0,Field(Call(copy,"Item",1L),"fusion"));
    }

    [Test]
    public void CatalogAndIndividualEquipmentRoundTrip()
    {
        for (int rank=1; rank<=7; rank++)
            for (int variant=1; variant<=(rank<4?2:3); variant++)
                for (int part=0; part<4; part++)
                    Call(Guild,"Grant",rank*100+variant*10+part);
        Assert.AreEqual(72,Items.Count);
        var duplicate = Call(Guild,"Grant",733);
        Call(Guild,"Equip",73L);
        Call(Guild,"SetLocked",72L,true);
        Assert.AreEqual("천뢰비화",Field(Property(duplicate,"Definition"),"name"));
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(73,Items.Count);
        Assert.AreEqual(73L,((long[])Field(Guild,"equipped"))[3]);
        Assert.AreEqual(true,Field(Items[71],"locked"));
        Assert.AreEqual(false,Field(Items[72],"locked"));
        Assert.AreEqual(74L,Field(Call(Guild,"Grant",110),"uid"));
    }

    [Test]
    public void LegacyCountsIncludeEquippedAndDoNotDuplicateOnReload()
    {
        var parse = Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        var owned = new int[28];
        owned[0]=2;
        owned[27]=1;
        string json = "{\"previewData\":{},\"guild\":{\"owned\":["+string.Join(",",owned)+"],\"worn\":[1,0,0,7]}}";
        var migrated = Field(parse.Invoke(null,new object[]{json}),"guild");
        Assert.AreEqual(3,((IList)Field(migrated,"items")).Count);
        CollectionAssert.AreEqual(new long[]{1,0,0,3},(long[])Field(migrated,"equipped"));
        Assert.AreEqual(703,Field(Call(migrated,"Worn",3),"definitionId"));
        SetField(Data,"guild",migrated);
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(3,Items.Count);
        Assert.AreEqual(7,Call(Guild,"RankAt",3));
    }

    [TestCase(1,110,0)] // Duplicate UID.
    [TestCase(2,999,0)] // Unknown definition.
    [TestCase(2,111,2)] // Gloves in the hat slot.
    [TestCase(2,110,3)] // Missing equipped item.
    [TestCase(3,110,0)] // UID already reaches the next allocation.
    public void InvalidEquipmentCannotLoad(int uid, int definitionId, int hat)
    {
        var parse = Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        string json = "{\"previewData\":{},\"guild\":{\"equipmentVersion\":1,\"nextUid\":3," +
            "\"equipped\":["+hat+",0,0,0],\"items\":[" +
            "{\"uid\":1,\"definitionId\":110,\"locked\":false}," +
            "{\"uid\":"+uid+",\"definitionId\":"+definitionId+",\"locked\":true}]}}";
        var error = Assert.Throws<System.Reflection.TargetInvocationException>(()=>parse.Invoke(null,new object[]{json}));
        Assert.AreEqual("JsonSerializationException",error.InnerException.GetType().Name);
    }

    object Stats(int level=0) => Call(Guild,"Stats",System.Activator.CreateInstance(Type("Expedition.CharacterStatus")),null,level);
    static int Pack(int id,int q=8000) => id*10001+q;
    object Wear(int id,params int[] options)
    {
        var item = Call(Guild,"Grant",id);
        SetField(item,"options",options);
        Call(Guild,"Equip",Field(item,"uid"));
        return item;
    }

    [Test]
    public void PrimaryStatsAndExpectedDpsWithoutOptions()
    {
        double[] expected = {51.25,57.12,65.76,80.67,100.08,131.51,207.75,365};
        for (int rank=0; rank<=7; rank++)
        {
            if (rank>0)
            {
                Wear(rank*100+11);
                Wear(rank*100+13);
            }
            var s = Stats();
            double dps = (double)Field(s,"attackPower") * (double)Field(s,"attackSpeed") *
                (1+(float)Field(s,"criticalChance")*((double)Field(s,"criticalDamage")-1));
            Assert.AreEqual(expected[rank],dps,.00501,"rank "+rank);
            Assert.AreEqual(1000d,Field(s,"maxHP"));
        }
        var member = Stats(1);
        Assert.AreEqual(40d,Field(member,"maxHP"));
        Assert.AreEqual(.30f,Field(member,"criticalChance"));
        Assert.AreEqual(2d,Field(member,"criticalDamage"));
        Assert.AreEqual(1.25d,Field(member,"attackSpeed"));
    }

    [Test]
    public void FusionAndPromotionPreserveRawQualityAndOrder()
    {
        var item = Wear(611,Pack(10,8500),Pack(10,10000),Pack(34,0),Pack(34,10000));
        SetField(item,"fusion",3);
        var s = Stats();
        Assert.AreEqual(.47+.0448+.05,(float)Field(s,"criticalChance"),1e-6);
        Assert.AreEqual(2.34,(double)Field(s,"criticalDamage"),1e-6);
        var before = (int[])Field(item,"options");
        Call(Guild,"Grant",611);
        var material = Call(Guild,"Grant",621);
        SetField(material,"fusion",3);
        Assert.AreEqual(true,Call(Guild,"Attempt",1L,3L,0d));
        Assert.AreEqual(711,Field(item,"definitionId"));
        Assert.AreEqual(0,Field(item,"fusion"));
        int[] after = (int[])Field(item,"options");
        Assert.AreEqual(5,after.Length);
        CollectionAssert.AreEqual(before,after.Take(4));
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        Assert.IsTrue(LoadSlot());
        CollectionAssert.AreEqual(after,(int[])Field(Items[0],"options"));
    }

    [Test]
    public void TwentyLinesStackShareAndExpireIndependently()
    {
        Wear(710,Pack(42),Pack(43),Pack(34,0),Pack(34,10000),Pack(36));
        Wear(711,Pack(8),Pack(9),Pack(10),Pack(10),Pack(13));
        Wear(712,Pack(19,10000),Pack(19,10000),Pack(17),Pack(18),Pack(39));
        Wear(713,Pack(41),Pack(41),Pack(22),Pack(23),Pack(38));
        var s = Stats();
        Assert.AreEqual(193d,(double)Field(s,"attackPower"),1e-6);
        Assert.AreEqual(1330d,(double)Field(s,"maxHP"),1e-6);
        Assert.AreEqual(.686,(float)Field(s,"criticalChance"),1e-6);
        Assert.AreEqual(2.15,(double)Field(s,"attackSpeed"),1e-6);
        var bonuses = Field(s,"bonuses");
        Assert.AreEqual(41d,(double)Call(bonuses,"Conditional",true,.3,0d),1e-6);
        Assert.AreEqual(18d,(double)Call(bonuses,"Conditional",true,.31,6d),1e-6);
        Assert.AreEqual(0d,Call(bonuses,"Conditional",true,.31,10d));
        Assert.AreEqual(1.16*1.15*1.06*1.4,(double)Call(bonuses,"DamageMultiplier",true,true),1e-6);
        var effect = System.Enum.Parse(Type("Expedition.EquipmentEffect"),"Reduction");
        Assert.AreEqual(11.64,(double)Call(bonuses,"Get",effect),1e-6);
        Assert.AreEqual(45.325,(double)Field(Stats(1),"attackPower"),1e-6);
    }

    [Test]
    public void QualityDistributionAndExclusivePools()
    {
        var balance = Type("Expedition.EquipmentBalance");
        var current = balance.GetProperty("Current").GetValue(null);
        var roll = (System.Func<int,System.Random,int>)System.Delegate.CreateDelegate(
            typeof(System.Func<int,System.Random,int>),current,balance.GetMethod("Roll"));
        var rng = new System.Random(753);
        int[] counts = new int[7], bounds = {2000,4000,6000,8000,9000,10000,10001};
        int[] expected = {10000,20000,40000,20000,6000,3000,1000};
        var ids = new int[44];
        int exclusive = 0;
        for(int i=0; i<100000; i++)
        {
            int packed = roll(i%4,rng), id = packed/10001, q = packed%10001;
            if(id<=28)
            {
                exclusive++;
                if((id-1)/7!=i%4) Assert.Fail("다른 부위 전용 옵션");
            }
            ids[id]++;
            counts[System.Array.FindIndex(bounds,b=>q<b)]++;
        }
        Assert.AreEqual(50000,exclusive,800);
        for(int i=0;i<7;i++) Assert.AreEqual(expected[i],counts[i],5*System.Math.Sqrt(expected[i]));
        for(int id=1;id<=43;id++) Assert.AreEqual(id<=28?50000d/28:50000d/15,ids[id],320);
    }
    [UnityTest]
    public IEnumerator EquipmentDamageAndOverkillRecovery()
    {
        Wear(713,Pack(26),Pack(25),Pack(29),Pack(31),Pack(38));
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        var hero = Field(Field(Run,"hero"),"stats");
        SetField(hero,"criticalChance",0f);
        Call(hero,"TakeFixedDamage",500d);
        var wave = (System.Array)Property(Run,"Members");
        SetField(Run,"front",wave.Length-1);
        var enemy = Field(wave.GetValue(wave.Length-1),"stats");
        SetField(enemy,"defense",0d);
        SetField(enemy,"toughness",0d);
        SetField(enemy,"maxHP",1d);
        Call(enemy,"Restore");
        double before = (double)Property(hero,"CurrentHP");
        Call(Run,"BasicAttack",Field(Run,"hero"),-1,wave.Length-1);
        Assert.AreEqual(0d,Property(enemy,"CurrentHP"));
        Assert.AreEqual(before + 10 + 30 + 100 + 140*.02,(double)Property(hero,"CurrentHP"),1e-6);
        Press("복귀");
        yield return null;
    }

    object Piece(int id, int fusion)
    {
        var item = Call(Guild,"Grant",id);
        SetField(item,"fusion",fusion);
        return item;
    }

    [TestCase(1,0,90,2)]
    [TestCase(2,1,80,2)]
    [TestCase(3,1,70,3)]
    [TestCase(4,2,60,4)]
    [TestCase(5,2,50,5)]
    [TestCase(6,3,40,6)]
    public void TranscendenceGuarantees(int rank,int max,int rate,int attempts)
    {
        int id = rank*100+11;
        var first = Piece(id,max);
        var second = Piece(id+10,max);
        var hat = Piece(id-1,max);
        for (int i=0;i<attempts;i++)
        {
            var target = i%2==0 ? first : second;
            var options = (int[])Field(target,"options");
            var material = Piece(id,max);
            Assert.AreEqual((decimal)rate,Call(Guild,"Rate",hat));
            Assert.AreEqual(i==attempts-1,Call(Guild,"Attempt",Field(target,"uid"),Field(material,"uid"),.999999d));
            Assert.AreEqual(3,Items.Count);
            if (i<attempts-1)
            {
                Assert.AreEqual(max,Field(target,"fusion"));
                CollectionAssert.AreEqual(options,(int[])Field(target,"options"));
                if (rank==6) Assert.AreEqual(new[]{100m,225m,381.25m,576.5625m,600m}[i],Call(Guild,"Essence",target));
            }
            else
            {
                Assert.AreEqual(0,Field(target,"fusion"));
                Assert.AreEqual(0m,Call(Guild,"Essence",i%2==0?second:first));
                int result=(int)Field(target,"definitionId");
                Assert.AreEqual(rank+1,result/100);
                Assert.AreEqual(1,result%10);
                if(rank>=4) Assert.AreEqual(i%2==0?1:2,result/10%10);
                else Assert.That(result/10%10,Is.InRange(1,rank==3?3:2));
            }
        }
    }

    [Test]
    public void FusionAndMaterialRules()
    {
        var target=Piece(611,1);
        Call(Guild,"Equip",1L);
        Assert.AreEqual(false,Call(Guild,"Eligible",target,target));
        Assert.AreEqual(false,Call(Guild,"Eligible",target,Piece(610,1)));
        Assert.AreEqual(false,Call(Guild,"Eligible",target,Piece(511,1)));
        var spare = Piece(621,3);
        Assert.AreEqual(false,Call(Guild,"Eligible",spare,target));
        Assert.AreEqual(false,Call(Guild,"Attempt",1L,4L,.75d));
        Assert.AreEqual(1,Field(target,"fusion"));
        Assert.AreEqual(75m,Call(Guild,"Rate",target));
        Piece(631,0);
        Assert.AreEqual(true,Call(Guild,"Attempt",1L,5L,.7499d));
        Assert.AreEqual(2,Field(target,"fusion"));
        SetField(Guild,"stones",4);
        Call(Guild,"BeginRoll",1L);
        var other=Piece(611,2);
        Assert.AreEqual(false,Call(Guild,"Eligible",target,other));
        Assert.Throws<System.Reflection.TargetInvocationException>(()=>Call(Guild,"BeginRoll",6L));
        var original = (int[])Field(target,"options");
        Call(Guild,"FinishRoll",1L,false);
        CollectionAssert.AreEqual(original,(int[])Field(target,"options"));
        Assert.AreEqual(0,Field(Guild,"stones"));
        Assert.Throws<System.Reflection.TargetInvocationException>(()=>Call(Guild,"BeginRoll",1L));
    }

    IEnumerator Snapshot(string name)
    {
        if (System.IO.File.Exists("Temp/GrowthPreview"))
            yield return Capture("Growth-"+name);
    }

    IEnumerator EnterGuild()
    {
        yield return null;
        host.GetComponentInChildren<Button>().onClick.Invoke();
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator GrowthScreensAndGuaranteedUpgrade()
    {
        var target=Wear(611,Pack(10,10000),Pack(8,8250),Pack(11,4530),Pack(39,7300));
        SetField(target,"fusion",2);
        Piece(621,0);
        Piece(631,3);
        Piece(621,3);
        yield return EnterGuild();
        Call(menu,"Show",1,1,0);
        Press("성장");
        Press("재료 #2");
        yield return Snapshot("Fusion");
        ReplaceSaveWriter((_,__)=>throw new System.IO.IOException("refine-test"));
        LogAssert.Expect(LogType.Error,new System.Text.RegularExpressions.Regex("저장 실패: refine-test"));
        Press("융합하기");
        Assert.AreEqual(4,Items.Count);
        Assert.AreEqual(2,Field(Items[0],"fusion"));
        ReplaceSaveWriter(Write);
        SetField(target,"fusion",3);
        for(int i=0;i<5;i++)
        {
            var material=Piece(621,3);
            Assert.AreEqual(false,Call(Guild,"Attempt",1L,Field(material,"uid"),.9999d));
        }
        Call(menu,"Growth",1L,false,0,0L);
        Press("재료 #3");
        yield return Snapshot("Transcend");
        Press("초월하기");
        Assert.AreEqual(711,Field(Items[0],"definitionId"));
        Assert.AreEqual(3,Items.Count);
        Assert.AreEqual(1L,((long[])Field(Guild,"equipped"))[1]);
        yield return Snapshot("Success");
        Press("복귀");
        yield return null;
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(711,Field(Items[0],"definitionId"));
        Assert.AreEqual(0,((int[])Field(Guild,"failures"))[21]);
    }

    [UnityTest]
    public IEnumerator EngravingAtomicSaveAndResume()
    {
        Wear(711,Pack(10,10000),Pack(8,8250),Pack(11,4530),Pack(39,7300),Pack(12,9320));
        SetField(Guild,"stones",12);
        yield return EnterGuild();
        Call(menu,"Show",1,1,0);
        Press("성장");
        Press("재각인");
        yield return Snapshot("Roll");
        var original=(int[])Field(Items[0],"options");
        const string submit = "재각인하기   ·   재각인석 5개";
        var failure = new System.Text.RegularExpressions.Regex("저장 실패: roll-test");
        ReplaceSaveWriter((_,__)=>throw new System.IO.IOException("roll-test"));
        LogAssert.Expect(LogType.Error,failure);
        Press(submit);
        Assert.AreEqual(12,Field(Guild,"stones"));
        Assert.IsNull(Field(Guild,"pendingRoll"));
        ReplaceSaveWriter(Write);
        Press(submit);
        var pending=(int[])Field(Field(Guild,"pendingRoll"),"options");
        Press("복귀");
        yield return null;
        Assert.IsTrue(LoadSlot());
        yield return EnterGuild();
        CollectionAssert.AreEqual(pending,(int[])Field(Field(Guild,"pendingRoll"),"options"));
        Assert.AreEqual(7,Field(Guild,"stones"));
        yield return Snapshot("Compare");
        ReplaceSaveWriter((_,__)=>throw new System.IO.IOException("roll-test"));
        LogAssert.Expect(LogType.Error,failure);
        Press("신규 적용");
        CollectionAssert.AreEqual(original,(int[])Field(Items[0],"options"));
        CollectionAssert.AreEqual(pending,(int[])Field(Field(Guild,"pendingRoll"),"options"));
        ReplaceSaveWriter(Write);
        Press("신규 적용");
        Press("복귀");
        yield return null;
        Assert.IsTrue(LoadSlot());
        Assert.IsNull(Field(Guild,"pendingRoll"));
        Assert.AreEqual(7,Field(Guild,"stones"));
        CollectionAssert.AreEqual(pending,(int[])Field(Items[0],"options"));
    }

    [Test]
    public void GrowthStateSurvivesReloadAndRetainsMissingTarget()
    {
        Piece(611,3);
        Piece(621,3);
        Assert.AreEqual(false,Call(Guild,"Attempt",1L,2L,.99d));
        SetField(Guild,"stones",4);
        Call(Guild,"BeginRoll",1L);
        var values=(int[])Field(Field(Guild,"pendingRoll"),"options");
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        Assert.IsTrue(LoadSlot());
        Assert.AreEqual(50m,Call(Guild,"Rate",Items[0]));
        Assert.AreEqual(100m,Call(Guild,"Essence",Items[0]));
        Assert.AreEqual(0,Field(Guild,"stones"));
        Items.Clear();
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        Assert.IsTrue(LoadSlot());
        CollectionAssert.AreEqual(values,(int[])Field(Field(Guild,"pendingRoll"),"options"));
        Assert.Throws<System.Reflection.TargetInvocationException>(()=>Call(Guild,"FinishRoll",1L,true));
        Assert.IsNotNull(Field(Guild,"pendingRoll"));
    }

    object Battle => Field(menu,"battle");
    object Hero => Field(Field(Run,"hero"),"stats");
    object Mob(int i) => Field(((System.Array)Property(Run,"Members")).GetValue(i),"stats");
    IList Events => (IList)Field(Battle,"recent");
    static double HP(object s) => (double)Property(s,"CurrentHP");

    void TestWave(int index)
    {
        Call(Battle,"Disconnect");
        SetField(Run,"wave",index);
        Call(Run,"EnterWave",false);
        SetField(Run,"seed",12345u);
        Call(Battle,"Connect");
        Events.Clear();
    }

    void Pulse(string kind, int target, double power, int delay=1, int repeats=1, string critical="Never", bool bypass=false)
    {
        var p = System.Activator.CreateInstance(Type("Expedition.CombatPulse"));
        SetField(p,"kind",System.Enum.Parse(Type("Expedition.AttackKind"),kind));
        SetField(p,"target",target);
        SetField(p,"coefficient",power);
        SetField(p,"remaining",delay);
        SetField(p,"interval",delay);
        SetField(p,"count",repeats);
        SetField(p,"critical",System.Enum.Parse(Type("Expedition.CriticalRule"),critical));
        SetField(p,"bypassDefense",bypass);
        Call(Run,"Schedule",p);
    }

    void Effect(object stats,string name,double value)
    {
        var effects = (IDictionary)Field(Field(stats,"bonuses"),"totals");
        effects[System.Enum.Parse(Type("Expedition.EquipmentEffect"),name)] = value;
    }

    [UnityTest]
    public IEnumerator AdditionalCannotChainOrCountAsNormal()
    {
        yield return EnterGuild();
        TestWave(0);
        var enemy=Mob(0);
        SetField(enemy,"maxHP",1000d);
        Call(enemy,"Restore");
        SetField(Hero,"criticalChance",.03f);
        Effect(Hero,"ExtraAttack",100);
        Effect(Hero,"AttackHeal",10);
        Effect(Hero,"FirstDamage",40);
        Call(Hero,"TakeFixedDamage",200d);
        Call(Run,"BasicAttack",Field(Run,"hero"),-1,0);
        Assert.AreEqual(2,Events.Count);
        Assert.AreEqual(true,Property(Events[0],"CaptainHit"));
        Assert.AreEqual(false,Property(Events[1],"CaptainHit"));
        Assert.AreEqual("Additional",Field(Events[1],"kind").ToString());
        Assert.AreEqual(true,Field(Events[0],"critical"));
        Assert.AreEqual(false,Field(Events[1],"critical"));
        Assert.AreEqual(690d,HP(enemy),1e-6);
        Assert.AreEqual(820d,HP(Hero));
        Pulse("Special",0,1,1,1,"Guaranteed");
        Call(Run,"Advance",1);
        Assert.AreEqual(3,Events.Count);
        Assert.AreEqual(false,Property(Events[2],"CaptainHit"));
        Assert.AreEqual(540d,HP(enemy),1e-6);
        Assert.AreEqual(820d,HP(Hero));
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator AreaKillsEachEnemyOnceAndClearsOnce()
    {
        yield return EnterGuild();
        TestWave(3);
        Effect(Hero,"Drain",3);
        Effect(Hero,"KillHeal",10);
        Effect(Hero,"ClearHeal",100);
        Call(Hero,"TakeFixedDamage",500d);
        long gold=(long)Field(Run,"earned");
        var mobs=(System.Array)Property(Run,"Members");
        long expected=mobs.Cast<object>().Sum(x=>(int)Field(x,"gold"));
        Pulse("Area",0,1);
        Pulse("Area",0,1);
        Call(Run,"Advance",1);
        Assert.AreEqual(3,Events.Count);
        Assert.AreEqual(1,Events.Cast<object>().Count(x=>(bool)Field(x,"cleared")));
        Assert.AreEqual(633d,HP(Hero),1e-6);
        Assert.AreEqual(gold+expected,Field(Run,"earned"));
        Call(Run,"Advance",49);
        Assert.AreEqual("Walking",Field(Run,"phase").ToString());
        Assert.AreEqual(gold+expected,Field(Run,"earned"));
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator RearKillAndPeriodicEffectsSurviveSave()
    {
        yield return EnterGuild();
        TestWave(3);
        Effect(Hero,"DotReduction",20);
        Effect(Hero,"Drain",50);
        SetField(Hero,"criticalChance",1f);
        Pulse("Periodic",1,100,2,4);
        Pulse("Periodic",-1,25,3,3);
        Call(Run,"Advance",3);
        Assert.AreEqual(980d,HP(Hero));
        Assert.AreEqual(0d,HP(Mob(1)));
        Assert.AreEqual(1,((IList)Field(Run,"pulses")).Count);
        Assert.AreEqual(false,Field(Events[0],"critical"));
        Assert.AreEqual(0d,Field(Events[0],"recovered"));
        Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
        var parse = Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
        var json = System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
        var clone = Field(parse.Invoke(null,new object[]{json}),"expedition");
        for(int i=0;i<6;i++) Call(clone,"Advance",1);
        Call(Run,"Advance",6);
        Assert.AreEqual(940d,HP(Hero));
        Assert.AreEqual(HP(Hero),HP(Field(Field(clone,"hero"),"stats")));
        Assert.AreEqual(0,((IList)Field(Run,"pulses")).Count);
        Pulse("Special",0,2);
        Call(Run,"Advance",50);
        Assert.AreEqual(2,Field(Run,"front"));
        Assert.AreEqual("ClosingGap",Field(Run,"phase").ToString());
        Call(Run,"Advance",22);
        Assert.AreEqual("Fighting",Field(Run,"phase").ToString());
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator DodgeDefenseAndRecoveryLimits()
    {
        yield return EnterGuild();
        TestWave(0);
        var mob=Mob(0);
        var enemy=((System.Array)Property(Run,"Members")).GetValue(0);
        SetField(mob,"attackPower",1000d);
        SetField(mob,"criticalChance",0f);
        SetField(Hero,"defense",1000d);
        SetField(Hero,"toughness",200d);
        Call(Hero,"TakeFixedDamage",10d);
        Effect(Hero,"Dodge",100);
        Effect(Hero,"DodgeHeal",4);
        Effect(Hero,"HitHeal",50);
        Call(Run,"BasicAttack",enemy,0,-1);
        Assert.AreEqual(994d,HP(Hero));
        Assert.AreEqual(true,Field(Events[0],"dodged"));
        Effect(Hero,"Dodge",0);
        Call(Run,"BasicAttack",enemy,0,-1);
        Assert.AreEqual(844d,HP(Hero),1e-6);
        Call(Hero,"Heal",500d);
        Assert.AreEqual(1000d,HP(Hero));
        Call(Hero,"TakeFixedDamage",1000d);
        Call(Hero,"Heal",1000d);
        Assert.AreEqual(0d,HP(Hero));
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator BattleAndCombatHistoryScreens()
    {
        Wear(711,Pack(10,10000),Pack(8),Pack(11),Pack(39),Pack(12));
        Wear(713,Pack(26),Pack(24),Pack(25),Pack(29),Pack(31));
        int fps=Time.captureFramerate;
        Time.captureFramerate=60;
        try
        {
            yield return EnterGuild();
            TestWave(3);
            Call(Hero,"TakeFixedDamage",450d);
            Call(Run,"Advance",22);
            for (int i=0;i<24 && Events.Count==0;i++) yield return null;
            Assert.IsNotEmpty(Events);
            Assert.AreEqual(true,Field(Events[0],"critical"));
            Call(menu,"Refresh");
            if (System.IO.File.Exists("Temp/CombatPreview")) yield return Capture("Combat-Hit");
            Call(Run,"Advance",75);
            Pulse("Area",0,.10);
            Pulse("Periodic",2,5,2,2);
            Pulse("Special",1,1,6);
            Call(Run,"Advance",6);
            Press("전투 기록");
            Assert.IsTrue(Events.Cast<object>().Any(x=>Field(x,"kind").ToString()=="Area"));
            if (System.IO.File.Exists("Temp/CombatPreview")) yield return Capture("Combat-History");
            Press("닫기");
            TestWave(3);
            Pulse("Area",0,.1);
            Call(Run,"Advance",1);
            Assert.AreEqual(3,Events.Count);
            Call(menu,"Refresh");
            if (System.IO.File.Exists("Temp/CombatPreview"))
            {
                for (int i=0;i<6;i++) yield return null;
                yield return Capture("Combat-Area");
            }
            Press("복귀");
            yield return null;
        }
        finally { Time.captureFramerate=fps; }
    }

    [UnityTest]
    public IEnumerator EquipmentSwitchPreservesPendingContactAndFractionalSpeed()
    {
        yield return EnterGuild();
        TestWave(0);
        var unit=Field(Run,"hero");
        Assert.AreEqual(120,Field(unit,"period"));
        Call(Run,"Advance",24);
        int contact=(int)Field(unit,"strike");
        Assert.Greater(contact,0);
        Wear(713,Pack(22),Pack(22),Pack(22),Pack(22),Pack(22));
        Call(Battle,"ApplyEquipment",false);
        Assert.AreEqual(contact,Field(unit,"strike"));
        Call(Run,"Advance",contact);
        Assert.AreEqual(1,Events.Count);
        Assert.AreEqual(true,Property(Events[0],"CaptainHit"));
        int ticks=0;
        double speed=(double)Field(Hero,"attackSpeed");
        for(int i=0;i<1000;i++) ticks+=(int)Call(unit,"NextPeriod");
        Assert.AreEqual(60000d/speed,ticks,1d);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator PenetrationIgnoreAndMinimumDamage()
    {
        yield return EnterGuild();
        TestWave(0);
        var victim=Mob(0);
        SetField(victim,"maxHP",2000d);
        Call(victim,"Restore");
        SetField(victim,"defense",2000d);
        Effect(Hero,"Penetration",50);
        Effect(Hero,"IgnoreDefense",100);
        SetField(Hero,"criticalChance",0f);
        Call(Run,"BasicAttack",Field(Run,"hero"),-1,0);
        Assert.AreEqual(1900d,HP(victim),1e-6);
        Pulse("Special",0,1);
        Pulse("Special",0,1,1,1,"Never",true);
        Call(Run,"Advance",1);
        Assert.AreEqual(40d,(double)Field(Events[1],"damage"),1e-6);
        Assert.AreEqual(1760d,HP(victim),1e-6);
        SetField(victim,"toughness",150d);
        Pulse("Special",0,1);
        Call(Run,"Advance",1);
        Assert.AreEqual(1759d,HP(victim),1e-6);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator FirstAttackResetsOnlyForNewWave()
    {
        yield return EnterGuild();
        TestWave(1);
        SetField(Hero,"criticalChance",0f);
        Effect(Hero,"FirstDamage",40);
        object LatestCaptainHit() => Events.Cast<object>().Last(x=>(bool)Property(x,"CaptainHit"));
        Call(Run,"Advance",40);
        Assert.AreEqual(140d,(double)Field(LatestCaptainHit(),"damage"),1e-6);
        Call(Run,"Advance",49+22+26);
        Assert.AreEqual(100d,(double)Field(LatestCaptainHit(),"damage"),1e-6);
        Assert.AreEqual(false,Field(LatestCaptainHit(),"first"));
        Assert.AreEqual(true,Field(LatestCaptainHit(),"cleared"));
        Call(Run,"Advance",49+97+40);
        Assert.AreEqual(true,Field(LatestCaptainHit(),"first"));
        Assert.AreEqual(140d,(double)Field(LatestCaptainHit(),"damage"),1e-6);
        Press("복귀");
        yield return null;
    }
#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator LabScenePresetsAndControls()
    {
        const string path="Assets/01. Scenes/Expedition Test Scene.unity";
        var data=Data;
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
        yield return null;
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        try
        {
            var battle=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren(Type("Expedition.ExpeditionBattle"))).Single();
            Assert.AreEqual(true,Property(battle,"LabReady"));
            SetField(battle,"labSpeed",0f);
            SetField(battle,"labHealth",10);
            for(int series=1;series<=3;series++)
            foreach(var pair in new[]{(5,2),(5,4),(7,4)})
            {
                Call(battle,"LabPreset",series,pair.Item1,pair.Item2);
                var guild=Field(Field(battle,"owner"),"guild");
                Assert.AreEqual(pair.Item2,((IList)Field(guild,"items")).Count);
                var tier=pair.Item1==5?"크로니클":"마스터";
                StringAssert.Contains("2세트 "+tier, (string)Call(battle,"SetStatus",series));
                StringAssert.Contains("4세트 "+(pair.Item2==4?tier:"—"), (string)Call(battle,"SetStatus",series));
            }
            SetField(battle,"labOption",1);
            SetField(battle,"labMembers",2);
            SetField(battle,"labIds",new[]{510,711,512,713});
            Call(battle,"StartLab");
            StringAssert.Contains("2세트 마스터     /     4세트 크로니클",(string)Call(battle,"SetStatus",1));
            Call(battle,"Jump",3);
            var sim=Field(battle,"run");
            Assert.AreEqual(2,((System.Array)Field(sim,"allies")).Length);
            Call(sim,"Advance",40);
            Assert.IsTrue(((IList)Field(battle,"recent")).Cast<object>().Any(x=>Field(x,"kind").ToString()=="Additional"));
            SetField(battle,"labOption",8);
            Call(battle,"LabPreset",1,5,4);
            var lab=Field(Field(battle,"owner"),"guild");
            Call(battle,"LabRefine",1,0d);
            Call(battle,"LabRefine",1,0d);
            Call(battle,"LabRefine",1,.999999d);
            Assert.AreEqual(125m,Call(lab,"Essence",Call(lab,"Worn",1)));
            Call(battle,"LabRefine",1,0d);
            Assert.AreEqual(6,Call(lab,"RankAt",1));
            Call(lab,"BeginRoll",2L);
            Call(lab,"FinishRoll",2L,true);
            Assert.AreEqual(96,Field(lab,"stones"));
            Assert.AreSame(data,Data);
            Assert.AreEqual(0,Items.Count);
            Assert.IsNull(Run);
            yield return null;
        }
        finally { UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene); }
        yield return null;
    }
#endif
    object Set => Field(Run,"heroSet");
    void EquipRanks(params int[] ids)
    {
        foreach (int id in ids)
        {
            var item=Call(Guild,"Grant",id);
            SetField(item,"options",Enumerable.Repeat(Pack(29),((int[])Field(item,"options")).Length).ToArray());
            Call(Guild,"Equip",Field(item,"uid"));
        }
    }

    [Test]
    public void MixedSetsUseEquippedSecondAndFourthRanks()
    {
        EquipRanks(710,711,612,513);
        Assert.AreEqual(7,Call(Guild,"SetRank",1,2));
        Assert.AreEqual(5,Call(Guild,"SetRank",1,4));
        EquipRanks(622,523);
        Assert.AreEqual(0,Call(Guild,"SetRank",1,4));
        Assert.AreEqual(7,Call(Guild,"SetRank",1,2));
        Assert.AreEqual(5,Call(Guild,"SetRank",2,2));
        EquipRanks(423);
        Assert.AreEqual(0,Call(Guild,"SetRank",2,2));
    }

    [UnityTest]
    public IEnumerator HeroMixedAndAdditional()
    {
        EquipRanks(710,711,612,513);
        yield return EnterGuild();
        TestWave(0);
        Effect(Hero,"ExtraAttack",100);
        SetField(Hero,"criticalChance",0f);
        SetField(Mob(0),"maxHP",5000d);
        Call(Mob(0),"Restore");
        for(int i=0;i<5;i++)Call(Run,"BasicAttack",Field(Run,"hero"),-1,0);
        Assert.AreEqual(5L,Field(Set,"flashes"));
        Assert.AreEqual(1L,Field(Set,"greatFlashes"));
        Assert.AreEqual(445d,(double)Field(Set,"damage"),1e-6);
        Assert.AreEqual(0,Field(Set,"charges"));
        Assert.AreEqual(3555d,HP(Mob(0)),1e-6);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator HeroNightCycleAndSave()
    {
        EquipRanks(710,711,712,713);
        int fps=Time.captureFramerate;
        Time.captureFramerate=60;
        try
        {
            yield return EnterGuild();
            TestWave(3);
            SetField(Mob(0),"maxHP",50000d);
            Call(Mob(0),"Restore");
            bool capture=System.IO.File.Exists("Temp/HeroPreview");
            Call(Run,"Advance",22);
            while((long)Field(Set,"flashes")<1 && (int)Field(Run,"combatTicks")<50) yield return null;
            Call(menu,"Refresh");
            if(capture) yield return Capture("Hero-Flash");
            if(capture)
            {
                while((int)Field(Run,"combatTicks")<442) yield return null;
            }
            else Call(Run,"Advance",442-(int)Field(Run,"combatTicks"));
            Assert.AreEqual(14L,Field(Set,"flashes"));
            Assert.AreEqual(2,Field(Set,"charges"));
            for(int i=0;i<22 && (long)Field(Set,"nights")==0;i++)yield return null;
            Assert.AreEqual(1L,Field(Set,"nights"));
            Assert.AreEqual(3L,Field(Set,"greatFlashes"));
            Assert.AreEqual(0,Field(Set,"hits"));
            Assert.AreEqual(0,Field(Set,"charges"));
            Call(menu,"Refresh");
            if(capture)
            {
                while((int)Field(Run,"combatTicks")<473) yield return null;
                yield return Capture("Hero-Wings");
                while((int)Field(Run,"combatTicks")<483) yield return null;
                yield return Capture("Hero-Upstroke");
                while((int)Field(Run,"combatTicks")<490) yield return null;
                Call(menu,"Refresh");
                yield return Capture("Hero-Night");
            }
            Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
            var parse=Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var json=System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
            var clone=Field(parse.Invoke(null,new object[]{json}),"expedition");
            int left=(int)((long)Field(Set,"until")-(long)Field(Run,"fightingTicks"));
            Call(clone,"Advance",left);
            for(int i=0;i<left;i++)Call(Run,"Advance",1);
            Assert.AreEqual(21L,Field(Set,"flashes"));
            Assert.AreEqual(9L,Field(Set,"greatFlashes"));
            Assert.AreEqual(0,Field(Set,"hits"));
            Assert.AreEqual(Field(Set,"damage"),Field(Field(clone,"heroSet"),"damage"));
            Assert.AreEqual(Field(Run,"seed"),Field(clone,"seed"));
            if(capture){ Press("전투 기록"); yield return Capture("Hero-History"); Press("닫기"); }
            Call(Run,"Advance",30);
            Assert.AreEqual(1,Field(Set,"hits"));
            Assert.AreEqual(9L,Field(Set,"greatFlashes"));
            Press("복귀");
            yield return null;
        }
        finally {Time.captureFramerate=fps;}
    }

    object Sword => Field(Run,"swordsman");

    [UnityTest]
    public IEnumerator SwordsmanRanksAndInterval()
    {
        EquipRanks(530,531);
        yield return EnterGuild();
        TestWave(3);
        for(int i=0;i<3;i++)
        {
            SetField(Mob(i),"maxHP",50000d);
            Call(Mob(i),"Restore");
        }
        Call(Run,"Advance",119);
        Assert.AreEqual(0L,Field(Sword,"thrusts"));
        Call(Run,"Advance",1);
        Assert.AreEqual(55d/1.15,(double)Field(Sword,"damage"),1e-6);
        EquipRanks(730,731,632,633);
        Call(Battle,"ApplyEquipment",false);
        Assert.AreEqual(4.368,(double)Call(Sword,"Coefficient",false),1e-9);
        Assert.AreEqual(1.584,(double)Call(Sword,"Coefficient",true),1e-9);
        Call(Run,"Advance",180);
        Assert.AreEqual(2L,Field(Sword,"thrusts"));
        Assert.AreEqual(1L,Field(Sword,"storms"));
        Assert.AreEqual(0,Field(Sword,"boltsLeft"));
        Assert.AreEqual(2*436.8+3*158.4,(double)Field(Sword,"damage"),1e-6);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator SwordsmanStormAndOfflineBolts()
    {
        EquipRanks(730,731,732,733);
        SetField(Items[1],"options",new[]{Pack(12),Pack(12),Pack(29),Pack(29),Pack(29)});
        int fps=Time.captureFramerate;
        Time.captureFramerate=60;
        try
        {
            yield return EnterGuild();
            TestWave(3);
            for(int i=0;i<3;i++)
            {
                SetField(Mob(i),"maxHP",50000d);
                SetField(Mob(i),"defense",1250d);
                Call(Mob(i),"Restore");
            }
            bool capture=System.IO.File.Exists("Temp/SwordPreview");
            IEnumerator Until(int tick)
            {
                if(!capture) Call(Run,"Advance",tick-(int)Field(Run,"combatTicks"));
                else for(int i=0;i<320 && (int)Field(Run,"combatTicks")<tick;i++) yield return null;
                Call(menu,"Refresh");
            }
            yield return Until(60);
            Assert.AreEqual(182d,(double)Field(Sword,"damage"),1e-6);
            if(capture) yield return Capture("Sword-Thrust");
            yield return Until(180);
            Assert.AreEqual(2L,Field(Sword,"thrusts"));
            Assert.AreEqual(1L,Field(Sword,"storms"));
            Assert.AreEqual(4,Field(Sword,"boltsLeft"));
            Assert.AreEqual(1057d,(double)Field(Sword,"damage"),1e-6);
            if(capture) yield return Capture("Sword-Storm");
            yield return Until(210);
            Assert.AreEqual(1L,Field(Sword,"bolts"));
            if(capture) yield return Capture("Sword-Lightning");
            Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
            var parse=Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var json=System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
            var clone=Field(parse.Invoke(null,new object[]{json}),"expedition");
            int steps=300-(int)Field(Run,"combatTicks");
            Call(clone,"Advance",steps);
            for(int i=0;i<steps;i++) Call(Run,"Advance",1);
            Assert.AreEqual(4L,Field(Sword,"bolts"));
            Assert.AreEqual(0,Field(Sword,"boltsLeft"));
            Assert.AreEqual(1517d,(double)Field(Sword,"damage"),1e-6);
            Assert.AreEqual(Field(Sword,"damage"),Field(Field(clone,"swordsman"),"damage"));
            Assert.AreEqual(Field(Run,"seed"),Field(clone,"seed"));
            for(int i=0;i<3;i++)
                Assert.AreEqual(HP(Mob(i)),HP(Field(((System.Array)Property(clone,"Members")).GetValue(i),"stats")));
            if(capture){Press("전투 기록");yield return Capture("Sword-History");Press("닫기");}
            Press("복귀");
            yield return null;
        }
        finally {Time.captureFramerate=fps;}
    }

    object Art => Field(Run,"artist");
    void ArtistWave()
    {
        TestWave(3);
        SetField(Hero,"attackPower",100d);
        SetField(Hero,"criticalChance",0f);
        for(int i=0;i<3;i++)
        {
            SetField(Mob(i),"maxHP",50000d);
            SetField(Mob(i),"defense",0d);
            Call(Mob(i),"Restore");
        }
    }

    [UnityTest]
    public IEnumerator ArtistMixedChain()
    {
        EquipRanks(720,721,622,623);
        yield return EnterGuild();
        ArtistWave();
        Effect(Hero,"ExtraAttack",100);
        for(int i=0;i<2;i++)Call(Run,"BasicAttack",Field(Run,"hero"),-1,0);
        Assert.AreEqual(2,((IList)Field(Art,"bombs")).Count);
        SetField(Mob(1),"maxHP",190d);
        Call(Mob(1),"Restore");
        SetField(Mob(0),"maxHP",50d);
        Call(Mob(0),"Restore");
        Pulse("Special",0,1);
        Call(Run,"Advance",1);
        Call(menu,"Refresh");
        Assert.AreEqual(2L,Field(Art,"explosions"));
        Assert.AreEqual(2L,Field(Art,"corpses"));
        Assert.AreEqual(49700d,HP(Mob(2)),1e-6);
        Assert.AreEqual(0,Field(Art,"charges"));
        Assert.AreEqual(0,((IList)Field(Art,"bombs")).Count);
        Assert.AreEqual(2,Field(Battle,"kills"));
        if(System.IO.File.Exists("Temp/ArtistPreview"))
        {
            yield return new WaitForSeconds(.18f);
            yield return Capture("Artist-Chain");
        }
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ArtistFuseAndMasterpieceKills()
    {
        EquipRanks(720,721,722,723);
        yield return EnterGuild();
        ArtistWave();
        var actor=Field(Run,"hero");
        Call(actor,"Ready",500);
        SetField(Art,"charges",7);
        Call(Run,"BasicAttack",actor,-1,0);
        SetField(Mob(1),"maxHP",300d);
        Call(Mob(1),"Restore");
        SetField(Mob(2),"maxHP",420d);
        Call(Mob(2),"Restore");
        Call(Run,"Advance",89);
        Assert.AreEqual(0L,Field(Art,"explosions"));
        Call(Run,"Advance",1);
        Assert.AreEqual(1L,Field(Art,"explosions"));
        Assert.AreEqual(0,Field(Art,"charges"));
        Call(Run,"Advance",60);
        Assert.AreEqual(1L,Field(Art,"masterpieces"));
        Assert.AreEqual(2L,Field(Art,"corpses"));
        Assert.AreEqual(2,Field(Art,"charges"));
        Assert.AreEqual(49270d,HP(Mob(0)),1e-6);
        Press("복귀");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ArtistMasterpieceAndSave()
    {
        EquipRanks(720,721,722,723);
        int fps=Time.captureFramerate;
        Time.captureFramerate=60;
        try
        {
            yield return EnterGuild();
            ArtistWave();
            bool capture=System.IO.File.Exists("Temp/ArtistPreview");
            if(!capture) SetField(Battle,"paused",true);
            IEnumerator WaitUntilCount(long count)
            {
                for(int i=0;i<500 && (long)Field(Art,"explosions")<count;i++)
                    if(capture) yield return null;
                    else Call(Run,"Advance",1);
                Assert.AreEqual(count,Field(Art,"explosions"));
                Call(menu,"Refresh");
            }
            yield return WaitUntilCount(1);
            Assert.AreEqual(180d,(double)Field(Art,"damage"),1e-6);
            if(capture){
                yield return Capture("Artist-Explosion");
                for(int frame=0;frame<8;frame++)yield return null;
                yield return Capture("Artist-Flame");
            }
            yield return WaitUntilCount(8);
            Assert.AreEqual(0,Field(Art,"charges"));
            Assert.AreEqual(1,((IList)Field(Art,"missiles")).Count);
            Assert.AreEqual(true,Call(Service,"SaveCurrentGame"));
            var parse=Type("SaveDataManager").GetMethod("ParseSlot",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var json=System.IO.File.ReadAllText((string)Call(Save,"GetPath"));
            var clone=Field(parse.Invoke(null,new object[]{json}),"expedition");
            int start=(int)Field(Run,"combatTicks");
            IEnumerator Until(int dt)
            {
                int goal=start+dt;
                while((int)Field(Run,"combatTicks")<goal)
                    if(capture)yield return null;
                    else Call(Run,"Advance",1);
                Call(menu,"Refresh");
            }
            yield return Until(44);
            if(capture)yield return Capture("Artist-Missile");
            yield return Until(59);
            Assert.AreEqual(0L,Field(Art,"masterpieces"));
            yield return Until(60);
            Assert.AreEqual(1L,Field(Art,"masterpieces"));
            Assert.AreEqual(2,Field(Art,"charges"));
            Assert.AreEqual(2550d,(double)Field(Art,"damage"),1e-6);
            Call(clone,"Advance",60);
            Assert.AreEqual(Field(Art,"damage"),Field(Field(clone,"artist"),"damage"));
            Assert.AreEqual(Field(Run,"seed"),Field(clone,"seed"));
            for(int i=0;i<3;i++)
                Assert.AreEqual(HP(Mob(i)),HP(Field(((System.Array)Property(clone,"Members")).GetValue(i),"stats")));
            if(capture)
            {
                Press("전투 기록"); yield return Capture("Artist-History"); Press("닫기");
                yield return Until(80);
                yield return Capture("Artist-Shock");
                yield return Until(112);
                yield return Capture("Artist-Cloud");
                yield return Until(134);
                yield return Capture("Artist-Dissolve");
            }
            SetField(Battle,"paused",false);
            Press("복귀");
            yield return null;
        }
        finally {Time.captureFramerate=fps;}
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator GauntletSets()
    {
        const string path="Assets/01. Scenes/Expedition Test Scene.unity";
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,
            new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
        yield return null;
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        try
        {
            var battle=scene.GetRootGameObjects().Select(x=>x.GetComponentInChildren(Type("Expedition.ExpeditionBattle"))).First(x=>x);
            SetField(battle,"labSpeed",0f);
            var level=Field(battle,"gauntlet");
            Assert.IsNotNull(level);
            battle.GetType().GetMethod("SelectLevel",new[]{level.GetType()}).Invoke(battle,new[]{level});
            object r=null;
            object Enemy(int i)=>Field(((System.Array)Property(r,"Members")).GetValue(i),"stats");
            for(int series=1;series<=3;series++)
            foreach(int preset in new[]{2,4,7})
            {
                Call(battle,"LabPreset",series,preset==7?7:5,preset==2?2:4);
                r=Field(battle,"run");
                Assert.AreEqual(12000d,HP(Enemy(0)));
                Assert.AreEqual(10000d,HP(Enemy(1)));
                Call(r,"Advance",180);
                Assert.Less(HP(Enemy(0)),12000d);
                Call(battle,"Jump",1);
                Assert.AreEqual(5,((IList)Property(Field(battle,"spawner"),"Active")).Count);
                Assert.AreEqual(100000d,HP(Enemy(0)));
                Call(r,"Advance",(int)Field(r,"entrance")+720);
                var set=Field(r,new[]{"","heroSet","artist","swordsman"}[series]);
                Assert.Greater((double)Field(set,"damage"),0);
                Assert.AreEqual(preset==2?0:preset==7?7:5,Field(set,"four"));
                Assert.Greater((long)Field(set,new[]{"","flashes","explosions","storms"}[series]),0);
                if(preset==7) Assert.Greater((long)Field(set,new[]{"","nights","masterpieces","bolts"}[series]),0);
                for(int i=1;i<=4;i++)
                    Assert.AreEqual(series!=1,HP(Enemy(i))<4000+500*i);
                if(series==2 && preset!=2)
                {
                    for(int i=1;i<=4;i++) Call(Enemy(i),"TakeFixedDamage",HP(Enemy(i))-1);
                    Call(r,"Advance",60);
                    Assert.AreEqual(4L,Field(set,"corpses"));
                }
                Debug.Log($"Gauntlet {series}/{preset} damage {Field(set,"damage")} hp {HP(Enemy(0))}");
                yield return null;
            }
            var fx=Field(battle,"effects");
            var bank=(AudioClip[])Field(fx,"cues");
            Assert.AreEqual(31,bank.Length);
            Assert.IsTrue(bank.All(c=>c && c.samples>0));
            var sprites=(Sprite[])Field(fx,"art");
            Assert.AreEqual(17,sprites.Count(s=>s && s.rect.width==256));
            var seed=Field(r,"seed");
            var ticks=Field(r,"combatTicks");
            float clock=(float)Field(fx,"clock");
            for(int id=0;id<10;id++) Call(fx,"Preview",id);
            yield return null;
            yield return null;
            Assert.AreEqual(clock,Field(fx,"clock"));
            Assert.Greater((int)Property(fx,"Live"),0);
            Assert.LessOrEqual((int)Property(fx,"SparkCount"),300);
            SetField(fx,"stepTime",1f/60);
            yield return null;
            Assert.AreEqual(clock+1f/60,(float)Field(fx,"clock"),.0001f);
            var background=Field(battle,"background") as SpriteRenderer;
            var original=background.sharedMaterial;
            int peak=0;
            long before=UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            for(int frame=0;frame<48;frame++)
            {
                SetField(fx,"stepTime",1f/30);
                yield return null;
                peak=System.Math.Max(peak,(int)Property(fx,"SparkCount"));
                if(frame==34)Assert.AreNotSame(original,background.sharedMaterial);
            }
            Assert.AreSame(original,background.sharedMaterial);
            Debug.Log($"Gauntlet VFX particles {peak}, managed heap {before} -> {UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()}");
            Assert.LessOrEqual(peak,300);
            SetField(fx,"sparksOn",false);
            yield return null;
            Assert.AreEqual(0,Property(fx,"SparkCount"));
            Assert.AreEqual(seed,Field(r,"seed"));
            Assert.AreEqual(ticks,Field(r,"combatTicks"));
            // Hold both previews across the change from boss to first escort.
            var camera=(Camera)Field(battle,"battleCamera");
            camera.aspect=9f/16;
            Call(fx,"Preview",2);
            Call(fx,"Preview",3);
            SetField(fx,"stepTime",.5f);
            IEnumerator CheckTarget()
            {
                yield return null;
                var enemy=(Component)Field(battle,"enemy");
                var ground=enemy.transform.position-Vector3.up*(float)Property(enemy,"GroundLift");
                // LateUpdate draws this frame's pose before the next Update advances recoil.
                yield return null;
                var ring=((SpriteRenderer)((IList)Field(fx,"artParts"))[0]);
                Assert.IsTrue(ring.enabled);
                Assert.Less(Vector3.Distance(ground,ring.transform.position),.001f);
                var visible=((IList)Field(fx,"pool")).Cast<SpriteRenderer>().Where(x=>x.enabled);
                foreach(int tile in new[]{4,7})
                {
                    var effect=visible.Single(x=>x.sprite==sprites[tile]);
                    Assert.AreEqual(ground.x,effect.transform.position.x,.001f);
                    Assert.Greater(effect.transform.position.y,ground.y);
                }
                Assert.AreEqual(2.4f*1.1f/4.65f,ring.transform.localScale.x/(2*camera.orthographicSize*camera.aspect),.001f);
            }
            yield return CheckTarget();
            Call(Enemy(0),"TakeFixedDamage",HP(Enemy(0))-1);
            Call(r,"Advance",150);
            Assert.AreEqual(1,Field(r,"front"));
            Assert.AreEqual(0,Field(r,"clears"));
            SetProperty(battle,"GodMode",true);
            yield return CheckTarget();
            Call(r,"Advance",650);
            Assert.Greater((int)Field(r,"clears"),0);
        }
        finally { UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene); }
        yield return null;
    }
#endif
}
