using System;
using Cysharp.Threading.Tasks;
using System.Linq;
using UnityEngine;
using static Expedition.GuildState;

namespace Expedition
{
    public sealed partial class GuildMenu
    {
        static string LevelTitle(int index) => index switch
        {
            0 => "숲길", 1 => "깊은 숲", 2 => "고블린 기수", _ => $"지역 {index+1}"
        };

        void SelectStage()
        {
            Unlock();
            var backdrop=Box(page,-4000,-4000,8720,9280,new Color(0,0,0,.7f));
            backdrop.raycastTarget=true;
            backdrop.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(()=>Show(0));
            battle.Covered=true;
            Box(page,70,370,580,540,Ink);
            Label("스테이지 선택",90,390,540,75,32,Gold);
            for(int i=0;i<battle.Levels.Length;i++)
            {
                int n=i;
                bool open=n<=State.unlocked;
                ButtonAt($"{n+1}   {LevelTitle(n)}"+(open ? "" : "   ·   이전 지역 돌파 필요"),
                    100,480+i*101,520,86,()=>
                {
                    if(n!=battle.LevelIndex) battle.SelectLevel(n);
                    Show(0);
                },n==battle.LevelIndex,open);
            }
            ButtonAt("닫기",230,803,260,76,()=>Show(0));
        }

        void BattlePage()
        {
            CampRewards();
            retry = ButtonAt("재도전",249,488,222,76,()=>
            {
                if (Run.phase == Phase.Finished) { battle.SelectLevel(battle.LevelIndex); Show(0); }
                else Notify("전투에서 패배하면 재도전할 수 있습니다.");
            });
        }

        void AskReward()
        {
            if (confirmation || opening || battle.Covered) return;
            long amount=Run.pending;
            int stored=Run.storedTicks;
            if (amount<=0) { Notify("아직 수령할 골드가 없습니다."); return; }

            var parent=page;
            page=confirmation=Node(parent,"보상 수령 확인",0,0,720,1280);
            battle.Covered=true;
            var shade=Box(page,-4000,-4000,8720,9280,new Color(.025f,.04f,.1f,.78f));
            shade.raycastTarget=true;
            shade.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(CancelReward);
            Box(page,62,407,596,438,Gold);
            Box(page,65,410,590,432,Ink);
            Label("모험 보상",90,438,540,68,34,White);
            Label($"{amount:N0} G",86,518,548,84,46,Gold);
            Label("모험단이 모은 골드를 수령할까요?",80,614,560,60,25,Muted);
            ButtonAt("취소",96,711,250,91,CancelReward);
            ButtonAt("수령",374,711,250,91,()=>
            {
                if (!confirmation) return;
                CancelReward();
                if (battle.TryCollect(amount,stored))
                {
                    until=0;
                    openedUntil=Time.unscaledTime+1.25f;
                    if (coinTarget) StartCoroutine(FlyGold(loot.rectTransform,coinTarget,page));
                }
                else Notify("수령하지 못했습니다. 다시 시도해 주세요.");
                Refresh();
            },true);
            page=parent;
        }

        void CancelReward()
        {
            if (!confirmation) return;
            confirmation.gameObject.SetActive(false);
            Destroy(confirmation.gameObject);
            confirmation=null;
            battle.Covered=false;
        }

        System.Collections.IEnumerator FlyGold(RectTransform from,UnityEngine.UI.Image target,RectTransform host)
        {
            const int count=9;
            const float duration=.62f, stagger=.074f;
            var coins=new RectTransform[count];
            Vector3 start=host.InverseTransformPoint(from.TransformPoint(from.rect.center));
            var icon=target.rectTransform;
            var scale=icon.localScale;
            Vector3 end=host.InverseTransformPoint(icon.TransformPoint(icon.rect.center));
            for (int i=0;i<count;i++)
            {
                var coin=Box(host,0,0,42,42,Color.white);
                coin.name="획득 골드";
                coin.sprite=target.sprite;
                coin.preserveAspect=true;
                coins[i]=coin.rectTransform;
                coins[i].pivot=Vector2.one*.5f;
                coin.gameObject.SetActive(false);
            }
            float elapsed=0;
            while(host && host.gameObject.activeInHierarchy && target && elapsed < duration+stagger*(count-1)+.18f)
            {
                float pulse=0;
                for (int i=0;i<count;i++)
                {
                    float t=(elapsed-i*stagger)/duration;
                    var coin=coins[i];
                    coin.gameObject.SetActive(t>=0 && t<1);
                    if(t>=0 && t<1)
                    {
                        float arc=4*t*(1-t);
                        float spread=90+24*(i%4);
                        coin.localPosition=Vector3.Lerp(start,end,t)+new Vector3(-spread,75+18*(i%3),0)*arc;
                        coin.localScale=Vector3.one*(.65f+.55f*arc);
                        coin.localRotation=Quaternion.Euler(0,0,24*Mathf.Sin(t*6.28f+i));
                    }
                    float since=(t-1)*duration;
                    if(since>=0 && since<.14f) pulse=Mathf.Max(pulse,Mathf.Sin(Mathf.PI*since/.14f));
                }
                icon.localScale=scale*(1+.24f*pulse);
                elapsed+=Time.unscaledDeltaTime;
                yield return null;
            }
            if (target) icon.localScale=scale;
            foreach(var coin in coins) if(coin) Destroy(coin.gameObject);
        }

        string Bonus(int rank) => slot switch
        {
            0 => $"강인함 +{Quality[rank]}",
            1 => $"치명타 +{Quality[rank]*1.5:0.#}%p   피해 +{Quality[rank]*5}%p",
            2 => $"방어력 +{Quality[rank]*12}",
            _ => $"공격 속도 +{Quality[rank]*.05:0.##}/초"
        };

        void Detail()
        {
            var w = EquippedSword;
            bool weapon = slot==4;
            int worn = weapon ? 0 : State.worn[slot];
            bool has = weapon ? w!=null : worn>0;
            ButtonAt("목록",20,132,126,68,()=>Show(1));
            Label(Slots[slot]+" 선택",156,132,400,68,32,Gold);
            ButtonAt("해제",564,132,136,68,()=>
            {
                if (Commit(0,g=>{ if (weapon) g.sword=null; else g.worn[slot]=0; },true))
                { Show(1,slot); Notify("장비를 해제했습니다."); }
            },false,has);
            GearIcon(page,slot,w,!has,28,225,109);
            Label(!has ? "장착한 장비가 없습니다" : weapon ? $"{w.WeaponName}   공격력 +{Power(w)}" :
                $"{Grade(worn)}   {Bonus(worn)}",154,215,542,118,25,White,TextAnchor.MiddleLeft);
            Label(weapon ? "보유 무기를 선택하세요" : "같은 등급 3개를 합성하면 다음 등급 1개를 얻습니다",18,335,684,54,22,Muted);
            var choices = new System.Collections.Generic.List<(int rank,Weapon item)>();
            if (weapon)
            {
                foreach (var item in data.myWeapons.Skip(data.soulWeapon?.waiting == true ? 1 : 0))
                    if (item != null && !string.IsNullOrEmpty(item.InstanceId))
                        choices.Add((1+(int)item.Rarity,item));
            }
            else
                for (int rank=7; rank>=1; rank--)
                    if (State.Count(slot,rank)>0) choices.Add((rank,null));

            const int capacity = 8;
            int pages = Math.Max(1,(choices.Count+capacity-1)/capacity);
            if (choices.Count==0) Label(weapon ? "먼저 검을 제작하세요." : "상점에서 장비를 획득하세요.",18,473,684,72,27,Muted);
            for (int i=0;i<capacity && pageIndex*capacity+i<choices.Count;i++)
            {
                var (rank,item) = choices[pageIndex*capacity+i];
                bool on = weapon ? State.Equipped(item) : worn==rank;
                int x = 20+(i%4)*172, y = 399+(i/4)*182;
                string name = weapon ? item.WeaponName : Grade(rank);
                var tile = ButtonAt("",x,y,164,172,()=>Inspect(rank,item));
                tile.name = "장비 "+name;
                Box(page,x,y,164,5,on ? Gold : Tint(rank));
                if (weapon)
                {
                    var art = Box(page,x+29,y+12,106,106,Color.clear);
                    art.preserveAspect=true;
                    game.aAResourceManager.SetSpriteAsync(item,art).Forget();
                }
                else
                {
                    GearIcon(page,slot,null,false,x+31,y+13,102);
                    Label($"×{State.Count(slot,rank)}",x+85,y+82,74,37,21,White,TextAnchor.MiddleRight);
                }
                if (on) Label("착용",x+3,y+5,57,34,18,Gold);
                Label(name,x+6,y+119,152,47,22,Tint(rank));
            }
            if (pages>1)
            {
                ButtonAt("이전",20,774,152,62,()=>Show(1,4,pageIndex-1),false,pageIndex>0);
                Label($"{pageIndex+1} / {pages}",225,774,270,62,23,Muted);
                ButtonAt("다음",548,774,152,62,()=>Show(1,4,pageIndex+1),false,pageIndex+1<pages);
            }
        }

        RectTransform inspection;
        void Inspect(int rank,Weapon item)
        {
            if (inspection) { inspection.gameObject.SetActive(false); Destroy(inspection.gameObject); }
            var parent=page;
            page=inspection=Node(parent,"장비 상세",0,0,720,1080);
            bool weapon=slot==4;
            bool on=weapon ? State.Equipped(item) : State.worn[slot]==rank;
            int old=weapon ? 0 : State.worn[slot];
            Box(page,20,852,680,219,Panel);
            Label(weapon ? item.WeaponName : $"{Grade(rank)} {Slots[slot]}",30,859,660,49,26,Tint(rank));
            Label(weapon ? $"공격력 +{Power(EquippedSword)}  →  +{Power(item)}" : $"{Bonus(old)}  →  {Bonus(rank)}",28,910,664,49,22,Mint);
            ButtonAt(on ? "착용 중" : "장착",40,977,weapon ? 640 : 312,76,()=>
            {
                if (weapon ? !data.myWeapons.Contains(item) : State.Count(slot,rank)<1) return;
                if (Commit(0,g=>{ if(weapon) g.sword=item.InstanceId; else g.worn[slot]=rank; },true))
                { Notify($"{Slots[slot]} 장착 완료"); Show(1); }
            },true,!on);
            if (!weapon) ButtonAt(rank==7 ? "최고 등급" : "합성",368,977,312,76,()=>
            {
                if(State.CanFuse(slot,rank) && Commit(0,g=>g.Fuse(slot,rank),true))
                { Show(1,slot); Notify($"{Grade(rank+1)} {Slots[slot]} 합성 성공"); }
            },false,State.CanFuse(slot,rank));
            page=parent;
        }

        void Roster()
        {
            int fame=Fame(data.enhanceCount);
            Label($"명성 Lv. {fame}     ·     고용 {State.levels.Length} / {fame}",20,133,680,72,34,Gold);
            Label(fame==MaxMembers ? "최고 명성 달성" : $"다음 명성까지 무기 강화 {FameGoals[fame]-data.enhanceCount}회",18,206,684,50,24,Muted);
            for(int i=0;i<MaxMembers;i++)
            {
                int n=i,y=279+i*181;
                bool hired=i<State.levels.Length;
                Box(page,20,y,680,162,Panel);
                var avatar = Node(page,Names[i],22,y+17,126,126).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                avatar.texture = members;
                avatar.uvRect = new Rect(i%2*.5f,(1-i/2)*.5f,.5f,.5f);
                avatar.raycastTarget = false;
                if (!hired) avatar.color = new Color(.82f,.85f,1,.8f);
                Label(Names[i]+(hired ? $"  Lv.{State.levels[i]}" : $"  ·  명성 {i+1}"),150,y+16,314,58,29,White,TextAnchor.MiddleLeft);
                if(hired)
                {
                    int level=State.levels[i];
                    var s=Run.allies[i].stats;
                    Label($"체력 {s.maxHP:N0}   공격력 {s.attackPower:N0}",150,y+79,312,54,23,Muted,TextAnchor.MiddleLeft);
                    ButtonAt(level==MaxLevel?"최고 레벨":$"훈련\n{Training(level):N0} G",463,y+22,216,116,()=>
                    {
                        if(Commit(Training(level),g=>g.levels[n]++,true)) Show(2);
                    },true,level<MaxLevel);
                }
                else
                {
                    Label("앞줄에서 단장을 보호",150,y+78,310,54,21,Muted,TextAnchor.MiddleLeft);
                    bool can = i==State.levels.Length && i<fame;
                    ButtonAt($"고용\n{1000000L<<i:N0} G",463,y+22,216,116,()=>
                    {
                        if(Commit(State.HireCost,g=>g.levels=g.levels.Append(1).ToArray(),true)) Show(2);
                    },can,can);
                }
            }
            Label("단원은 순서대로 피해를 받고 다음 원정 시작 시 부활합니다.",18,1004,684,68,21,Muted);
        }

    }
}
