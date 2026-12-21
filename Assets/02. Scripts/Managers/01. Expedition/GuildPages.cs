using System;
using System.Linq;
using UnityEngine;
using static Expedition.GuildState;

namespace Expedition
{
    public sealed partial class GuildMenu
    {
        void BattlePage()
        {
            Box(page,0,110,720,182,Ink);
            for (int i=0; i<battle.Levels.Length; i++)
            {
                int n = i;
                string title = i switch {0=>"숲길",1=>"깊은 숲",2=>"고블린 기수",_=>battle.Levels[i].name};
                ButtonAt($"{i+1}   {title}",16+232*i,125,224,68,() =>
                {
                    Unlock();
                    if (n > State.unlocked) { Notify("이전 스테이지를 한 번 돌파하세요."); return; }
                    if (n != battle.LevelIndex && battle.SelectLevel(n)) Show(0);
                },n == battle.LevelIndex);
            }
            wave = Label("",12,200,696,46,24,Gold);
            formation = Label("",12,244,696,42,22,White);
            Box(page,0,910,720,180,Ink);
            Icon(page,6,22,944,88);
            income = Label("",124,924,376,72,25,Gold,TextAnchor.MiddleLeft);
            Label("최대 8시간 보관",124,990,350,46,21,Muted,TextAnchor.MiddleLeft);
            meter = Box(page,24,1054,672,8,Mint).rectTransform;
            ButtonAt("수령",506,939,188,96,()=>{ if (Run.pending>0) battle.Collect(); else Notify("수령할 골드가 없습니다."); Refresh(); },true);
            retry = ButtonAt("재도전",249,488,222,76,()=>
            {
                if (Run.phase == Phase.Finished) { battle.SelectLevel(battle.LevelIndex); Show(0); }
                else Notify("전투에서 패배하면 재도전할 수 있습니다.");
            });
        }

        void Equipment()
        {
            var w = EquippedSword;
            var s = Run.hero.stats;
            double score = Rating(s) + Run.allies.Sum(a => Rating(a.stats));
            Label("단장 장비",18,147,247,64,28,Gold);
            Label("전원 적용",455,147,247,64,25,Muted);
            Box(page,0,250,720,452,Gold);
            var art = Node(page,"Captain",0,252,720,448).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            art.texture = portrait;
            art.uvRect = new Rect(0,.03f,1,.94f);
            art.raycastTarget = false;
            for (int i=0; i<5; i++)
            {
                int n=i, rank=i==4 ? (w==null ? 0 : Mathf.Min(7,(int)w.Rarity+1)) : State.worn[i];
                int x = i==0 ? 291 : (i==1 || i==4 ? 20 : 562);
                int y = i==0 ? 121 : i<=2 ? 306 : 514;
                ButtonAt("",x,y,138,152,()=>Show(1,n));
                var rim=Box(page,x,y,138,5,Tint(rank));
                if(rank>=3) lights.Add((rim,Tint(rank),rank));
                Icon(page,i,x+22,y+6,94,rank==0);
                Label(rank==0 ? Slots[i] : Grade(rank),x+3,y+99,132,44,22,rank==0 ? Muted : Tint(rank));
            }
            Label("모험단 전투력",26,723,322,84,30,White,TextAnchor.MiddleLeft);
            Label($"{score:N0}",340,723,350,84,43,Gold,TextAnchor.MiddleRight);
            string[] keys = {"공격력","방어력","공격 속도","강인함","치명타 확률","치명타 피해"};
            string[] values = {$"{s.attackPower:N0}",$"{s.defense:N0}",$"{s.attackSpeed:0.##}/초",$"{s.toughness:N0}",$"{s.criticalChance*100:0.#}%",$"{s.criticalDamage*100:0.#}%"};
            for(int i=0;i<6;i++)
            {
                int x=20+344*(i%2), y=820+84*(i/2);
                Box(page,x,y,336,76,Panel);
                Label(keys[i],x+16,y,167,76,23,Muted,TextAnchor.MiddleLeft);
                Label(values[i],x+184,y,136,76,26,White,TextAnchor.MiddleRight);
            }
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
            Icon(page,slot,28,225,109,!has);
            Label(!has ? "장착한 장비가 없습니다" : weapon ? $"{w.WeaponName}   공격력 +{Power(w)}" :
                $"{Grade(worn)}   {Bonus(worn)}",154,215,542,118,25,White,TextAnchor.MiddleLeft);
            Label(weapon ? "보유 무기   ·   장착 중 판매 및 강화 불가" : "같은 등급 3개로 확정 승급  ·  착용 중이면 자동 교체",18,338,684,54,21,Muted);
            if (weapon) { Weapons(w); return; }
            for(int rank=7;rank>=1;rank--)
            {
                int r=rank, y=402+(7-r)*95, count=State.Count(slot,r);
                Box(page,18,y,684,88,Panel);
                var delta = Quality[r]-Quality[worn];
                string diff = slot switch
                {
                    0 => $"{delta:+0;-0;0}",
                    1 => $"{delta*1.5:+0.#;-0.#;0}%p",
                    2 => $"{delta*12:+0;-0;0}",
                    _ => $"{delta*.05:+0.##;-0.##;0}/초"
                };
                Label($"{Grade(r)}   ×{count}     ({diff})",32,y+2,345,40,23,Tint(r),TextAnchor.MiddleLeft);
                Label(Bonus(r),32,y+42,345,40,20,White,TextAnchor.MiddleLeft);
                ButtonAt(worn==r ? "착용 중" : "장착",390,y+9,145,68,()=>
                {
                    if(State.Count(slot,r)>0 && Commit(0,g=>g.worn[slot]=r,true))
                    { Notify($"{Grade(r)} {Slots[slot]} 장착   ·   {Bonus(r)}"); Show(1); }
                },count>0 && worn!=r,count>0 && worn!=r);
                ButtonAt(r==7 ? "최고" : "승급",545,y+9,145,68,()=>
                {
                    if(State.CanFuse(slot,r) && Commit(0,g=>g.Fuse(slot,r),true))
                    { Show(1,slot); Notify($"{Grade(r+1)} {Slots[slot]} 승급 성공"); }
                },false,State.CanFuse(slot,r));
            }
        }

        void Weapons(Weapon current)
        {
            var inventory = data.myWeapons.Skip(data.soulWeapon?.waiting == true ? 1 : 0).Where(w=>w!=null && !string.IsNullOrEmpty(w.InstanceId))
                .OrderByDescending(Power).ToList();
            int pages = Math.Max(1,(inventory.Count+4)/5);
            if(inventory.Count==0) Label("강화 화면에서 먼저 검을 제작하세요.",20,540,680,86,27,Muted);
            for(int i=0;i<5 && pageIndex*5+i<inventory.Count;i++)
            {
                var choice = inventory[pageIndex*5+i];
                int y=400+111*i;
                bool on = State.Equipped(choice);
                Icon(page,4,18,y+6,84);
                Label(choice.WeaponName,119,y,386,52,24,Tint(1+(int)choice.Rarity),TextAnchor.MiddleLeft);
                Label($"공격력 +{Power(choice)}   ({Power(choice)-Power(current):+0;-0;0})",119,y+50,386,44,22,Mint,TextAnchor.MiddleLeft);
                ButtonAt(on?"착용 중":"장착",519,y+10,174,78,()=>
                {
                    if(data.myWeapons.Contains(choice) && Commit(0,g=>g.sword=choice.InstanceId,true))
                    { Show(1); Notify($"{choice.WeaponName} 장착"); }
                },!on,!on);
            }
            ButtonAt("이전",25,984,175,74,()=>Show(1,4,pageIndex-1),false,pageIndex>0);
            Label($"{pageIndex+1} / {pages}",236,984,248,74,26,Muted);
            ButtonAt("다음",520,984,175,74,()=>Show(1,4,pageIndex+1),false,pageIndex+1<pages);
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

        void Shop()
        {
            Label("보급소",20,139,680,80,38,Gold);
            Label("모자 · 장갑 · 갑옷 · 신발 중 한 부위 지급",16,222,688,48,24,Muted);
            for(int i=0;i<2;i++)
            {
                bool daily = i==0;
                int y=301+i*341;
                bool available=!daily || State.daily<Day;
                Box(page,20,y,680,315,Panel);
                Icon(page,daily?6:5,39,y+37,146);
                Label(daily?"오늘의 장비":"왕실 장비 상자",203,y+10,475,76,30,White,TextAnchor.MiddleLeft);
                Label(daily?"커먼 80%   언커먼 20%\n매일 오전 9시 초기화 (한국 시간)":
                    "커먼 55%   언커먼 30%   레어 12%\n유니크 2.7%   크로니클 0.3%",202,y+86,474,96,22,Muted,TextAnchor.MiddleLeft);
                ButtonAt(!available?"구매 완료":daily?"구매   1,000 G":"열기   25,000 G",54,y+201,612,88,()=>DrawBox(daily),available,available);
            }
            Label($"레어 이상 확정까지 최대 {10-State.pity}회  ·  왕실 상자 한정",10,980,700,82,24,Mint);
        }

        void DrawBox(bool daily)
        {
            if(daily && State.daily>=Day) return;
            int part=UnityEngine.Random.Range(0,4), rank=0;
            if(!Commit(daily?DailyCost:BoxCost,g=>rank=g.Draw(daily,part,UnityEngine.Random.Range(0,10000)))) return;
            Show(3);
            var mask=Box(page,-4000,-4000,8720,9280,new Color(.025f,.04f,.1f,.93f));
            mask.raycastTarget=true;
            Label("장비 획득",20,240,680,96,42,Gold);
            Icon(page,part,217,375,286);
            Label($"{Grade(rank)} {Slots[part]}",20,678,680,94,42,Tint(rank));
            Label($"보유 수량   {State.Count(part,rank)}",20,781,680,60,26,White);
            ButtonAt("확인",50,903,290,96,()=>Show(3));
            ButtonAt("장비 보기",380,903,290,96,()=>Show(1,part),true);
        }
    }
}
