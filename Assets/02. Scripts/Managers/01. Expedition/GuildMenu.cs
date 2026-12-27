using System;
using System.Collections;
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
        Texture2D atlas, portrait, members;
        GameObject retry;
        readonly List<(Image edge, Color tint, int rank)> lights = new();
        Font font;
        readonly List<Behaviour> hidden = new();
        Text balance, report, income, wave, formation;
        RectTransform meter;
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
            var flag = Icon(anchor,7,-51,5,110);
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
            portrait = Resources.Load<Texture2D>("Sprite/GuildCaptain");
            members = Resources.Load<Texture2D>("Sprite/GuildMembers");
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.enabled) hidden.Add(canvas);
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (camera.enabled && camera.targetTexture == null) hidden.Add(camera);
            foreach (var item in hidden) item.enabled = false;
            world = Instantiate(prefab);
            battle = world.GetComponentInChildren<ExpeditionBattle>();
            battle.Integrated = true;
            font = battle.Font;
            overlay = new GameObject("Guild UI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var root = overlay.GetComponent<Canvas>();
            root.renderMode = RenderMode.ScreenSpaceOverlay;
            root.sortingOrder = 31000;
            var blocker = overlay.AddComponent<Image>();
            blocker.color = Color.clear;
            sheet = Node(overlay.transform,"Safe area",0,0,720,1280);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = Vector2.one * .5f;
            Fit();
            yield return null;
            opening = false;
            if (!battle || Run == null || game.currentData != data) { Close(); yield break; }
            Unlock();
            if (State.pendingRoll != null) Show(1);
            else if (weapons) Show(1,4); else Show(0);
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
            if (bounds != PhoneLayout.ContentArea(Screen.safeArea)) Fit();
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (slot >= 0 || tab != 0) Show(slot >= 0 ? 1 : 0);
                else Close();
                return;
            }
            foreach (var light in lights)
                light.edge.color = Color.Lerp(light.tint, Color.white,
                    .35f + .35f * Mathf.Sin(Time.unscaledTime * (1 + light.rank * .42f)));
            if (Time.unscaledTime < refresh) return;
            Refresh();
        }

        void Refresh()
        {
            refresh = Time.unscaledTime + .2f;
            balance.text = $"{game.gold.Value:N0} G";
            report.text = Time.unscaledTime < until ? feedback : tab == 0 ? battle.Notice : "";
            if (tab != 0) return;
            retry.SetActive(Run.phase == Phase.Finished);
            meter.localScale = new Vector3((float)Run.storedTicks / ExpeditionRun.Capacity,1,1);
            income.text = $"{Run.pending:N0} G    ·    " + (Run.Full ? "8시간 가득 참" :
                $"시간당 {(Run.played == 0 ? 0 : Run.earned * 216000d / Run.played):N0} G");
            SetDisplay();
            latestHit.text = battle.recent.Count == 0 ? "첫 교전 준비 중" : Describe(battle.recent[battle.recent.Count-1]);
            wave.text = Run.phase == Phase.Finished ? "패배  ·  재도전하세요" :
                $"전투 {Run.wave + 1} / {Run.waves.Length}     ·     {Run.clears:N0}회 돌파";
            formation.text = $"단장  {Run.hero.stats.CurrentHP:N0} / {Run.hero.stats.maxHP:N0} HP";
            for (int i=0; i<Run.allies.Length; i++)
                formation.text += $"     {Names[i]}  {Run.allies[i].stats.CurrentHP:N0}";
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
            tab = index; slot = part; pageIndex = offset;
            page = Node(sheet,"Guild",0,0,720,1280);
            battle.Covered = tab != 0;
            if (tab != 0) Box(page,-4000,-4000,8720,9280,Ink);
            Box(page,0,0,720,110,Ink);
            Icon(page,7,20,16,76);
            Label(new[]{"모험단","공용 장비","단원 관리","장비 상점"}[tab],104,14,216,78,36,White,TextAnchor.MiddleLeft);
            balance = Label("",310,15,247,76,26,Gold,TextAnchor.MiddleRight);
            ButtonAt("복귀",578,20,122,68,Close);
            Box(page,0,108,720,2,Gold);
            if (tab == 0) BattlePage();
            if (tab == 1)
            {
                if (State.pendingRoll != null) CompareRoll();
                else if (growth != null) growth();
                else if (slot < 0) Equipment();
                else Detail();
            }
            if (tab == 2) Roster();
            if (tab == 3) Shop();
            Box(page,0,1090,720,190,Ink);
            report = Label("",16,1090,688,64,24,Mint);
            for (int i=0; i<4; i++)
            {
                int n = i;
                ButtonAt(new[]{"전투","장비","단원","상점"}[i],12+i*176,1160,166,98,()=>Show(n),i==tab);
            }
            Refresh();
        }
    }
}
