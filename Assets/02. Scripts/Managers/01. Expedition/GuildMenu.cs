using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Expedition.GuildState;

namespace Expedition
{
    public sealed partial class GuildMenu : MonoBehaviour
    {
        static readonly Color Ink = Hex("111829"), Panel = Hex("202E46"), Rim = Hex("455778"),
            Gold = Hex("FFCF79"), Muted = Hex("B2C1DB"), Mint = Hex("82E6CB"), White = Hex("FAF6EF");
        static readonly string[] Ranks = { "728399","DFDFE5","79E596","68C1FF","D599FF","FFAF56","FF7282","FFE674" };
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var c); return c; }
        static Color Tint(int rank) => Hex(Ranks[Mathf.Clamp(rank, 0, 7)]);
        static string Grade(int rank) => rank == 0 ? "비어 있음" : ((ERarity)(rank-1)).ToString();
        GameManager game;
        UserData data;
        GuildState State => data.guild;
        ExpeditionBattle battle;
        GameObject world, overlay;
        RectTransform sheet, page;
        Texture2D atlas, members;
        GameObject retry;
        readonly List<(Image edge, Color tint, int rank)> lights = new();
        Font font;
        readonly List<Behaviour> hidden = new();
        Text report, income;
        ShowGold goldDisplay;
        Image coinTarget;
        RectTransform chest, confirmation;
        PlayPatternWipe wipe;
        Texture2D camp;
        Text[] campFonts;
        Text hourly;
        Material fireMaterial;
        RectTransform campFlag;
        Image[] hours = new Image[8];

        RawImage Tile(Transform parent,int u,int v,int w,int h,float x,float y,float width,float height)
        {
            var art=Node(parent,"Camp",x,y,width,height).gameObject.AddComponent<RawImage>();
            art.texture=camp;
            art.uvRect=new Rect(u/128f,1-(v+h)/128f,w/128f,h/128f);
            art.raycastTarget=false;
            return art;
        }

        Text CampText(Transform parent,string value,int x,int y,int w,int h,int size,int face,Color tint)
        {
            var label=Label(value,x,y,w,h,size,tint);
            label.transform.SetParent(parent,false);
            label.font=campFonts[face].font;
            var edge=label.gameObject.AddComponent<Outline>();
            edge.effectColor=new Color(.09f,.045f,.03f,.94f);
            edge.effectDistance=new Vector2(2,-2);
            return label;
        }

        RectTransform CampButton(string title,int x,int y,int w,int h,Action click)
        {
            var hit=Box(page,x,y,w,h,Color.clear);
            hit.name=title;
            hit.raycastTarget=true;
            var button=hit.gameObject.AddComponent<Button>();
            button.targetGraphic=hit;
            button.onClick.AddListener(()=>{if (!opening) click();});
            return hit.rectTransform;
        }

        Texture2D fieldArt,props;
        RawImage campLight,loot,glint;
        float openedUntil;
        readonly RectTransform[] sparks=new RectTransform[5], party=new RectTransform[2];

        RawImage Art(Transform parent,Texture2D sheetArt,int u,int v,int w,int h,float x,float y,float width,float height)
        {
            var art=Tile(parent,0,0,1,1,x,y,width,height);
            art.texture=sheetArt;
            art.uvRect=new Rect(u/256f,1-(v+h)/256f,w/256f,h/256f);
            return art;
        }

        RawImage Glow(Transform parent,float x,float y,float w,float h,Color tint)
        {
            var light=Art(parent,props,160,188,64,64,x,y,w,h);
            light.color=tint;
            return light;
        }

        void Sign(string title,string caption,int x,int width,Action click,bool back=false)
        {
            var root=CampButton(title,x,6,width,90,click);
            var wood=Art(root,props,0,0,128,80,0,-31,width,118);
            root.GetComponent<Button>().targetGraphic=wood;
            CampText(root,caption,back?35:22,12,back?width-50:width-44,72,26,1,White);
            if(back){
                for(int j=0;j<5;j++) Box(root,18+j*3,45-j*3,3,6+j*6,White);
                Box(root,33,45,10,6,White);
            }
            else for(int j=0;j<4;j++) Box(root,width-36+j*3,42+j*3,21-6*j,3,Gold);
        }

        void CampHeader()
        {
            if(!camp){
                fieldArt=Resources.Load<Texture2D>("Sprite/GuildField");
                props=Resources.Load<Texture2D>("Sprite/GuildProps");
                camp=Resources.Load<Texture2D>("Sprite/GuildCamp");
                campFonts=Resources.Load<GameObject>("GuildCampFonts").GetComponentsInChildren<Text>(true);
            }
            campFlag=Art(page,fieldArt,96,128,96,128,5,0,72,92).rectTransform;
            campFlag.pivot=new Vector2(.5f,1);
            campFlag.anchoredPosition=new Vector2(41,0);
            string level=LevelTitle(battle.LevelIndex);
            if(tab==0) Sign(level+" · 변경",level,82,190,SelectStage);
            else CampText(page,tab==1?"공용 장비":"단원 관리",84,10,186,78,32,1,White);
            coinTarget=goldDisplay ? goldDisplay.CopyDisplay(Node(page,"보유 골드",278,13,307,82)) : null;
            Sign("복귀","복귀",590,124,Close,true);
        }

        void CampFoot(int offset = 0)
        {
            if(tab==0){
                float height=Mathf.Max(1280,bounds.height/sheet.localScale.y);
                var turf=Node(page,"야영지",0,910,720,370);
                var grass=Resources.Load<Texture2D>("Sprite/GuildMeadow");
                float depth=Mathf.Max(392,height*.27f);
                for(int i=0;i<2;i++){
                    var tile=Tile(turf,0,0,128,128,i*360,370-depth,360,depth);
                    tile.texture=grass;
                    tile.color=new Color(.87f,.94f,.86f,1);
                    if(i==1) tile.uvRect=new Rect(.18f,0,.82f,1);
                }
            }
            else if (!EquipmentOverview) Box(page,0,1090,720,190,Hex("172121"));
            for(int i=0;i<3;i++){
                int n=i;
                string name=i==0?"전투":i==1?"장비":"단원";
                var root=CampButton(name,14+234*i,1100+offset,224,179,()=>Show(n));
                Glow(root,-12,97,253,78,Color.black);
                Art(root,props,0,80+52*i,96,52,7,59,210,95);
                Glow(root,24,68,176,40,Color.black);
                if(i==tab) Glow(root,-8,-40,240,199,new Color(1,.8f,.14f,.95f));
                if(i==0) Art(root,fieldArt,128,0,128,128,51,-22,122,122);
                else if(i==1) Art(root,fieldArt,0,128,96,128,65,-22,96,124);
                else for(int k=0;k<2;k++){
                    int id=k;
                    var a=Tile(root,0,0,1,1,10+82*k,-16+k*3,120,120);
                    party[k]=a.rectTransform;
                    a.texture=members;
                    a.uvRect=new Rect(id%2*.5f,(1-id/2)*.5f,.5f,.5f);
                }
                if(tab==0) Art(root,props,160,132,80,56,i==1?165:0,103,60,44);
                var wood=Art(root,props,128,0,128,54,36,111,152,64);
                if(i!=tab) wood.color=new Color(.78f,.77f,.75f);
                root.GetComponent<Button>().targetGraphic=wood;
                CampText(root,name,34,112,156,62,26,0,i==tab?Gold:White);
            }
            report=CampText(page,"",14,tab==0?843:1036,692,52,24,2,Mint);
        }

        void CampRewards()
        {
            var panel=Tile(page,64,48,64,32,14,918,364,142);
            panel.color=new Color(.72f,1,.84f,.92f);
            var root=panel.rectTransform;
            Art(root,props,96,188,64,56,17,15,51,44);
            income=CampText(root,"",76,9,267,50,33,1,Gold);
            income.alignment=TextAnchor.MiddleLeft;
            hourly=CampText(root,"",24,53,324,36,22,2,White);
            hourly.alignment=TextAnchor.MiddleLeft;
            CampText(root,"최대 8시간",18,87,120,40,20,2,White);
            Box(root,139,95,211,23,Hex("100D0C"));
            for(int j=0;j<8;j++){
                Box(root,142+j*26,98,24,17,Hex("535147"));
                hours[j]=Box(root,142+j*26,98,24,17,Hex("FFB52E"));
                Box(hours[j].transform,0,0,24,4,Hex("FFF197"));
                Box(hours[j].transform,0,14,24,3,Hex("C77122"));
            }
            var site=Node(page,"야영지 천막",390,910,330,176);
            Glow(site,-12,85,372,121,Color.black);
            Art(site,fieldArt,0,0,128,128,74,-63,240,211);
            Art(site,props,96,132,64,56,72,93,68,60);
            campLight=Glow(site,-62,7,238,213,new Color(1,.48f,.08f,.8f));
            Art(site,fieldArt,192,128,64,48,0,96,98,65);
            var flame=Art(site,fieldArt,192,176,64,80,4,19,90,108);
            if(!fireMaterial){
                fireMaterial=new Material(Resources.Load<Shader>("GuildCampfire"));
                fireMaterial.SetTexture("_NoiseTex",Resources.Load<Texture2D>("Sprite/GuildNoise"));
                var region=flame.uvRect;
                fireMaterial.SetVector("_Region",new Vector4(region.x,region.y,region.width,region.height));
            }
            flame.material=fireMaterial;
            for(int i=0;i<sparks.Length;i++) sparks[i]=Box(site,0,0,4,5,Gold).rectTransform;
            Art(site,props,160,132,80,56,3,135,54,39);
            chest=Node(page,"보상 상자",523,957,188,117);
            var hit=Box(chest,0,0,188,117,Color.clear);
            hit.raycastTarget=true;
            glint=Glow(chest,-20,-10,145,145,Gold);
            loot=Art(chest,props,96,80,64,52,0,35,99,80);
            var badge=Tile(chest,0,0,128,128,96,24,90,90);
            badge.texture=Resources.Load<Texture2D>("Sprite/GuildChest");
            var collect=chest.gameObject.AddComponent<Button>();
            collect.targetGraphic=badge;
            collect.onClick.AddListener(AskReward);
            openedUntil=0;
        }

        void AnimateCamp()
        {
            float t=Time.unscaledTime;
            campFlag.localRotation=Quaternion.Euler(0,0,2*Mathf.Sin(t*2));
            for(int k=0;k<2;k++)
                party[k].anchoredPosition=new Vector2(10+82*k,16-k*3+2*Mathf.Sin(t*3+k*2));
            if(tab!=0) return;
            float flicker=Mathf.Sin(15*t)+.5f*Mathf.Sin(23*t);
            campLight.color=new Color(1,.48f,.08f,.73f+.12f*flicker);
            for(int i=0;i<sparks.Length;i++){
                float age=Mathf.Repeat(t*(.78f+i*.09f)+i*.23f,1);
                sparks[i].anchoredPosition=new Vector2(47+16*Mathf.Sin(i*5+age*4),-85+94*age);
                sparks[i].localScale=Vector3.one*(1-age);
            }
            bool open=Run.Full || t<openedUntil;
            loot.uvRect=open?new Rect(160/256f,124/256f,.25f,66/256f):new Rect(96/256f,124/256f,.25f,52/256f);
            loot.rectTransform.anchoredPosition=new Vector2(0,open?-13:-35);
            loot.rectTransform.sizeDelta=new Vector2(99,open?102:80);
            glint.color=new Color(1,.8f,.17f,open?1:Run.pending>0 ? .48f+.24f*Mathf.Sin(t*4):0);
        }

        int tab, slot = -1, pageIndex;
        float refresh, until;
        string feedback;
        Rect bounds;
        EnhanceSword smith;
        bool opening;
        InputActions controls;
        internal void OpenWeapons()
        {
            if (!opening && !world && isActiveAndEnabled) StartCoroutine(Open(true));
        }
        Weapon EquippedSword => data.myWeapons.FirstOrDefault(State.Equipped);
        ExpeditionRun Run => battle.Run;

        void Start()
        {
            game = GameManager.Instance;
            smith = FindAnyObjectByType<EnhanceSword>();
            atlas = Resources.Load<Texture2D>("Sprite/GuildIcons");
            var grid = GetComponent<GridLayoutGroup>();
            grid.constraintCount = 5;
            grid.spacing = new Vector2(170, 0);
            var anchor = Node(transform, "GoGuild", 0,0,8,120);
            var sibling = transform.Find("GoAchieve");
            if (sibling)
            {
                var back = Instantiate(sibling.Find("IconBack"),anchor,false);
                back.name="IconBack";
            }
            var flag = Icon(anchor,7,0,0,125);
            var iconRect=flag.rectTransform;
            iconRect.anchorMin=iconRect.anchorMax=iconRect.pivot=Vector2.one*.5f;
            iconRect.anchoredPosition=sibling ? ((RectTransform)sibling.Find("Icon")).anchoredPosition : Vector2.zero;
            if (sibling)
            {
                var caption=Instantiate(sibling.Find("Text (TMP)"),anchor,false);
                caption.GetComponent<TMPro.TMP_Text>().text="모험";
                caption.gameObject.SetActive(true);
            }
            flag.raycastTarget = true;
            var enter = flag.gameObject.AddComponent<Button>();
            enter.targetGraphic = flag;
            enter.onClick.AddListener(() => { if (!opening && !world) StartCoroutine(Open()); });
        }

        IEnumerator Open(bool weapons = false)
        {
            if (smith && smith.isEnhancing || game.currentData == null || game.currentData.pendingEnhancement != null)
            {
                game.ShowNotice("강화를 마친 뒤 모험단에 입장하세요.");
                yield break;
            }
            opening = true;
            data = game.currentData;
            data.guild ??= new GuildState();
            var prefab = Resources.Load<GameObject>("GuildBattle");
            if (!prefab)
            {
                game.ShowNotice("모험단 전투 데이터를 불러오지 못했습니다.");
                opening = false;
                yield break;
            }
            controls = FindAnyObjectByType<InputActions>();
            if (controls) controls.SetGuildOpen(true);
            goldDisplay=FindAnyObjectByType<ShowGold>(FindObjectsInactive.Include);
            wipe=FindAnyObjectByType<PlayPatternWipe>(FindObjectsInactive.Include);
            if (wipe && !wipe.gameObject.activeSelf) wipe.gameObject.SetActive(true);
            var wipeCanvas = wipe ? wipe.GetComponentInParent<Canvas>().rootCanvas : null;
            if (wipe) yield return wipe.PlayInAsync().ToCoroutine();
            if (!isActiveAndEnabled || game.currentData != data)
            {
                Close();
                if (wipe) yield return wipe.PlayOutAsync().ToCoroutine();
                yield break;
            }

            members = Resources.Load<Texture2D>("Sprite/GuildMembers");
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas != wipeCanvas && canvas.isRootCanvas && canvas.enabled) hidden.Add(canvas);
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (camera.enabled && camera.targetTexture == null) hidden.Add(camera);
            foreach (var item in hidden) item.enabled = false;
            world = Instantiate(prefab);
            battle = world.GetComponentInChildren<ExpeditionBattle>();
            battle.Integrated = true;
            battle.Transitioning = true;
            font = battle.Font;
            overlay = new GameObject("Guild UI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var root = overlay.GetComponent<Canvas>();
            root.renderMode = RenderMode.ScreenSpaceOverlay;
            root.sortingOrder = wipeCanvas ? wipeCanvas.sortingOrder - 1 : 31000;
            var blocker = overlay.AddComponent<Image>();
            blocker.color = Color.clear;
            sheet = Node(overlay.transform,"Safe area",0,0,720,1280);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = Vector2.one * .5f;
            Fit();
            yield return null;
            if (!battle || Run == null || game.currentData != data)
            {
                Close();
                if (wipe) yield return wipe.PlayOutAsync().ToCoroutine();
                yield break;
            }
            Unlock();
            if (State.pendingRoll != null) Show(1);
            else if (weapons) Show(1,4); else Show(0);
            if (wipe) yield return wipe.PlayOutAsync().ToCoroutine();
            if (battle) battle.Transitioning = false;
            opening = false;
        }

        void Fit()
        {
            bounds = PhoneLayout.ContentArea(Screen.safeArea);
            sheet.localScale = Vector3.one * Mathf.Min(bounds.width / 720, bounds.height / 1280);
            sheet.anchoredPosition = bounds.center - new Vector2(Screen.width,Screen.height)*.5f;
        }

        void OnDisable() { if (world || overlay) Close(); }
        void Close()
        {
            opening = false;
            if (world) { world.SetActive(false); Destroy(world); }
            if (overlay) { overlay.SetActive(false); Destroy(overlay); }
            if (fireMaterial) Destroy(fireMaterial);
            fireMaterial=null;
            world = overlay = null;
            foreach (var item in hidden) if (item) item.enabled = true;
            hidden.Clear();
            if (controls) controls.SetGuildOpen(false);
            until = 0;
        }

        void Unlock()
        {
            if (Run.clears > 0) State.unlocked = Mathf.Max(State.unlocked,
                Mathf.Min(battle.Levels.Length - 1, battle.LevelIndex + 1));
        }

        void Update()
        {
            if (!world || opening) return;
            if (game.currentData != data) { Close(); return; }
            if (bounds != PhoneLayout.ContentArea(Screen.safeArea)) { Fit(); Show(tab,slot,pageIndex); }
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (confirmation) CancelReward();
                else if (battle.Covered && tab==0) Show(0);
                else if (slot >= 0 || tab != 0) Show(slot >= 0 ? 1 : 0);
                else Close();
                return;
            }
            AnimateCamp();
            foreach (var light in lights)
                light.edge.color = Color.Lerp(light.tint, Color.white,
                    .35f + .35f * Mathf.Sin(Time.unscaledTime * (1 + light.rank * .42f)));
            if (Time.unscaledTime < refresh) return;
            Refresh();
        }

        void Refresh()
        {
            refresh = Time.unscaledTime + .2f;
            report.text = Time.unscaledTime < until ? feedback : tab == 0 ? battle.Notice : "";
            if (tab != 0) return;
            retry.SetActive(Run.phase == Phase.Finished);
            float progress=8f*Run.storedTicks/ExpeditionRun.Capacity;
            for(int j=0;j<8;j++) hours[j].rectTransform.localScale=new Vector3(Mathf.Clamp01(progress-j),1,1);
            income.text=$"{Run.pending:N0} G";
            hourly.text=(Run.Full ? "8시간 가득 참" :
                Run.sampledTicks == 0 ? "첫 돌파 후 평균 표시" : $"시간당 {Run.Hourly:N0} G");

            SetDisplay();
            latestHit.text = battle.recent.Count == 0 ? "첫 교전 준비 중" : Describe(battle.recent[battle.recent.Count-1]);
        }

        void Notify(string message)
        {
            feedback = message;
            until = Time.unscaledTime + 2.6f;
            if (report) report.text = message;
        }

        bool Commit(long cost, Action<GuildState> change, bool update = false, long growthUid = 0)
        {
            if (game.currentData != data || cost < 0 || game.gold.Value < cost)
            { Notify("골드가 부족합니다."); return false; }
            var old = State;
            var next = growthUid == 0 ? old.Copy() : old.GrowthCopy(growthUid);
            change(next);
            var hero = Run.hero;
            var oldStats = hero.stats;
            var oldArtist = Run.artist;
            var oldSwordSet = Run.swordsman;
            var oldSet = Run.heroSet;
            int period = hero.period, contact = hero.contact;
            double fraction = hero.fraction;
            var allies = Run.allies;
            bool ok = false;
            try
            {
                ok = game.traitService.TrySaveAction(() =>
                {
                    data.guild = next;
                    game.gold.Value -= cost;
                    if (update)
                    {
                        Run.allies = allies.Select(a => a.Copy()).ToArray();
                        battle.ApplyEquipment();
                    }
                });
            }
            finally
            {
                if (!ok)
                {
                    data.guild = old;
                    Run.swordsman = oldSwordSet;
                    Run.artist = oldArtist;
                    Run.heroSet = oldSet;
                    hero.stats = oldStats;
                    hero.period = period;
                    hero.fraction = fraction;
                    hero.contact = contact;
                    Run.allies = allies;
                    battle.RestoreSpeed();
                    Notify("저장하지 못했습니다. 다시 시도해 주세요.");
                }
            }
            return ok;
        }

        static RectTransform Node(Transform parent,string name,float x,float y,float w,float h)
        {
            var r = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = Vector2.up;
            r.anchoredPosition = new Vector2(x,-y);
            r.sizeDelta = new Vector2(w,h);
            return r;
        }
        static Image Box(Transform parent,float x,float y,float w,float h,Color c)
        {
            var image = Node(parent,"Panel",x,y,w,h).gameObject.AddComponent<Image>();
            image.color = c;
            image.raycastTarget = false;
            return image;
        }
        Text Label(string s,float x,float y,float w,float h,int size,Color c,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var t = Node(page,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(16,size);
            t.resizeTextMaxSize = size;
            t.alignment = align;
            t.supportRichText = false;
            t.text = s;
            t.color = c;
            t.raycastTarget = false;
            return t;
        }
        RawImage Icon(Transform parent,int i,float x,float y,float size,bool empty=false)
        {
            var icon = Node(parent,"Icon",x,y,size,size).gameObject.AddComponent<RawImage>();
            icon.texture = atlas;
            icon.uvRect = new Rect(i%3/3f, (2-i/3)/3f, 1f/3,1f/3);
            icon.raycastTarget = false;
            if (empty) icon.color = new Color(.66f,.74f,.83f,.32f);
            return icon;
        }
        GameObject ButtonAt(string title,float x,float y,float w,float h,Action click,bool primary=false,bool active=true)
        {
            var face = Box(page,x,y,w,h,!active ? Ink : primary ? Gold : Panel);
            face.name = title;
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.interactable = active;
            button.onClick.AddListener(() => { if (button.isActiveAndEnabled && button.interactable) click(); });
            Box(face.transform,0,h-3,w,3,primary ? Hex("B37B3C") : Rim);
            var caption = Label(title,7,0,w-14,h,25,!active ? Muted : primary ? Ink : White);
            caption.rectTransform.SetParent(face.transform,false);
            return face.gameObject;
        }

        void Show(int index, int part=-1, int offset=0) => DrawPage(index,part,offset,null);

        void DrawPage(int index, int part, int offset, Action growth)
        {
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            lights.Clear();
            confirmation=null;
            tab = index; slot = part; pageIndex = offset;
            page = Node(sheet,"Guild",0,0,720,1280);
            battle.Covered = tab != 0;
            if (tab != 0) Box(page,-4000,-4000,8720,9280,Ink);
            if (EquipmentOverview && State.pendingRoll == null && growth == null)
            {
                Equipment();
                Refresh();
                return;
            }
            CampHeader();
            CampFoot();
            if (tab == 0) BattlePage();
            if (tab == 1)
            {
                if (State.pendingRoll != null) CompareRoll();
                else if (growth != null) growth();
                else Detail();
            }
            if (tab == 2) Roster();
            // Pin both bars to the usable phone area. Keep the central artwork at its original aspect.
            float extra = Mathf.Max(0, (bounds.height / sheet.localScale.y - 1280) / 2);
            foreach (RectTransform child in page)
            {
                float y = -child.anchoredPosition.y;
                if (y < 0) continue;
                if (y < (tab == 0 ? 204 : 110)) child.anchoredPosition += Vector2.up * extra;
                if (child==report.rectTransform || y >= (tab == 0 ? 910 : 1090)) child.anchoredPosition += Vector2.down * extra;
            }
            if (tab == 0)
            {
                Box(page,-4000,-4100-extra,8720,4100,Ink);
                Box(page,-4000,1280+extra,8720,4100,Ink);
                Box(page,-4000,-extra,4000,1280+2*extra,Ink);
                Box(page,720,-extra,4000,1280+2*extra,Ink);
            }
            Refresh();
        }
    }
}
