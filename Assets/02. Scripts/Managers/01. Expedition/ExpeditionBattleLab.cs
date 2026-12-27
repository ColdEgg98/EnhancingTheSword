#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Expedition
{
    public sealed partial class ExpeditionBattle
    {
        bool LabScene => !Integrated && gameObject.scene.path == "Assets/01. Scenes/Expedition Test Scene.unity";
        ExpeditionLevel gauntlet;
        int audition;
        bool showFx=true;
        static readonly string[] FxNames={"백야","폭발","걸작","오기조원","대섬광","치명타","시체 폭발","섬광","찌르기","낙뢰"};
        static readonly string[] FxQuality={"하","중","상"};
        bool labActive;
        float labSpeed = 1;
        int growthSlot;
        bool showGrowth, rolled;
        string growthResult;
        int labSeed = 12345, labMembers, labOption, labHealth = 1;
        readonly int[] labIds = new int[4];
        readonly int[] labFusion = new int[4];
        static readonly string[] SeriesLabels = { "없음","용사","예술가","검수" };
        static readonly string[] GradeLabels = { "유니크","크로니클","신화","마스터" };

        [MenuItem("Tools/Expedition/Battle Lab")]
        static void OpenLab()
        {
            var window = EditorWindow.GetWindow<BattleLabWindow>("Battle Lab");
            window.minSize = new Vector2(380,420);
            window.Show();
        }

        void LabPreset(int series,int rank,int count)
        {
            for(int i=0;i<4;i++)
            {
                labIds[i] = count==4 || count==2 && (i==1 || i==3) ? rank*100+series*10+i : 0;
                labFusion[i] = 0;
            }
            StartLab();
        }

        void StartLab()
        {
            if (!LabScene || owner != preview || !SelectedLevel) return;
            labActive = true;
            GodMode = false;
            Disconnect();
            run = null;
            preview.materials.Clear();
            preview.previewData.goldRef = 0;
            SelectLevel(SelectedLevel);
        }

        void ConfigureLab()
        {
            rolled = labOption == 8;
            growthResult = "";
            var g = preview.guild = new GuildState { levels = Enumerable.Repeat(10,labMembers).ToArray() };
            var rng = new System.Random(labSeed);
            int[] effects = { 0,24,26,23,34,36,29,12 };
            for (int i=0;i<4;i++)
            {
                if (labIds[i]==0) continue;
                var item = g.Grant(labIds[i]);
                item.fusion = labFusion[i];
                item.options = Array.Empty<int>();
                if (labOption == 8) EquipmentBalance.Current.Fill(item,rng);
                g.Equip(item.uid);
            }
            ApplyEquipment(true);
            g.stones=100;
            if (labOption is >0 and <8)
            {
                var bonus=run.hero.stats.bonuses;
                var effect=EquipmentBalance.Current.Decode(effects[labOption]*10001);
                if (labOption==4) bonus.buffs.Add(new EquipmentBonuses.Buff { effect=effect.effect,value=50,seconds=5 });
                else bonus.totals[effect.effect]=labOption switch {2=>20,5=>50,6=>100,7=>50,_=>100};
            }
            if(SelectedLevel==gauntlet)
            {
                void Tune(ExpeditionRun.Fighter f,int hp,int power,int armor)
                {
                    f.stats.maxHP=hp;
                    f.stats.attackPower=power;
                    f.stats.defense=armor;
                }
                Tune(run.waves[0][0],12000,12,80);
                Tune(run.waves[0][1],10000,10,50);
                Tune(run.waves[1][0],100000,25,150);
                for(int i=1;i<=4;i++) Tune(run.waves[1][i],4000+500*i,6,30);
            }
            foreach (var mob in run.waves.SelectMany(x=>x)) mob.stats.maxHP *= labHealth;
            foreach(var body in companions) if(body) body.enabled=false;
            run.seed=unchecked((uint)labSeed);
            run.Restart();
        }

        string SetStatus(int series)
        {
            string Tier(int n)
            {
                int rank=preview.guild.SetRank(series,n);
                return rank==0?"—":GradeLabels[rank-4];
            }
            return $"{SeriesLabels[series]}     2세트 {Tier(2)}     /     4세트 {Tier(4)}";
        }

        void Jump(int index)
        {
            Disconnect();
            run.wave=index;
            run.storedTicks=0;
            run.hero.stats.Restore();
            foreach(var ally in run.allies) ally.stats.Restore();
            run.EnterWave(false);
            Connect();
        }

        static bool Key(string label) => GUILayout.Button(label,GUILayout.Height(24));

        void LabRefine(int slot, double roll)
        {
            var guild = preview.guild;
            var target = guild.Worn(slot);
            if (target == null || target.Definition.Rank==7 || guild.pendingRoll!=null) return;
            var material = guild.Grant(target.definitionId);
            if (GuildState.Transcending(target)) material.fusion = target.fusion;
            bool success = roll < 0 ? guild.Refine(target.uid,material.uid) : guild.Attempt(target.uid,material.uid,roll);
            growthResult = success ? "제련 성공" : "실패 · 재료만 소모";
            ApplyEquipment();
        }

        void GrowthPanel()
        {
            var g = preview.guild;
            if (!rolled)
            {
                if (Key("현재 설정에 옵션 추첨 후 재시작")) { labOption=8; StartLab(); }
                return;
            }
            if (g.pendingRoll==null)
                growthSlot=GUILayout.Toolbar(growthSlot,new[]{"모자","장갑","갑옷","신발"});
            var target=g.Worn(growthSlot);
            if (target==null) { GUILayout.Label("착용한 부위를 선택하세요."); return; }
            GUILayout.Label($"{target.Definition.name} +{target.fusion}   ·   재각인석 {g.stones}");
            void Lines(int[] options)
            {
                foreach(int packed in options)
                {
                    var o=EquipmentBalance.Current.Decode(packed);
                    int q=EquipmentBalance.Quality(packed);
                    string unit=o.unit=="고정" ? "" : o.unit;
                    GUILayout.Label($"{o.name} +{o.Value(target.Definition.Rank,q):0.##}{unit}   ({q/100d:0.##}%)");
                }
            }
            Lines(target.options);
            if (g.pendingRoll!=null)
            {
                EditorGUILayout.LabelField("새 옵션",EditorStyles.boldLabel);
                Lines(g.pendingRoll.options);
                GUILayout.BeginHorizontal();
                if(Key("기존 유지")) g.FinishRoll(target.uid,false);
                if(Key("신규 적용") && g.pendingRoll!=null) {g.FinishRoll(target.uid,true); ApplyEquipment();}
                GUILayout.EndHorizontal();
                return;
            }
            if(target.Definition.Rank<7)
            {
                string mode=GuildState.Transcending(target)?"초월":"융합";
                GUILayout.Label($"{mode} {g.Rate(target):0.######}%    정수 {g.Essence(target):0.######}   ·   재료 자동 지급");
                GUILayout.BeginHorizontal();
                if(Key(mode+" 시도")) LabRefine(growthSlot,-1);
                if(Key("성공 테스트")) LabRefine(growthSlot,0);
                using(new EditorGUI.DisabledScope(g.Rate(target)>=100))
                    if(Key("실패 테스트")) LabRefine(growthSlot,.999999);
                GUILayout.EndHorizontal();
            }
            using(new EditorGUI.DisabledScope(g.stones<target.options.Length))
                if(Key($"재각인 · {target.options.Length}개")) g.BeginRoll(target.uid);
            GUILayout.Label(growthResult);
        }

        internal void LabPanel()
        {
            if(gauntlet && Key("Set Gauntlet · 강화 고블린 + 슬라임 → 보스 + 고블린 4"))
                SelectLevel(gauntlet);
            if(SelectedLevel==gauntlet && labActive)
                for(int i=0;i<run.Members.Length;i++)
                {
                    var mob=run.Members[i].stats;
                    string title=run.Boss ? i==0?"고블린 기수":$"호위 {i}" : i==0?"고블린":"슬라임";
                    GUILayout.Label($"{title}   HP {mob.CurrentHP:N0} / {mob.maxHP:N0}");
                }
            showFx=EditorGUILayout.Foldout(showFx,"전투 연출 미리보기",true);
            if(showFx && effects && run!=null){
                GUILayout.BeginHorizontal();
                audition=EditorGUILayout.Popup(audition,ImpactEffects.SoundNames);
                if(Key("효과음 듣기"))effects.Cue(audition);
                GUILayout.EndHorizontal();
                effects.mix=EditorGUILayout.Slider("추가 효과음",effects.mix,0,1);
                int pick=GUILayout.SelectionGrid(-1,FxNames,5);
                if(pick>=0)effects.Preview(pick);
                effects.quality=GUILayout.Toolbar(effects.quality,FxQuality);
                GUILayout.BeginHorizontal();
                effects.sparksOn=GUILayout.Toggle(effects.sparksOn,"입자");
                effects.shaderOn=GUILayout.Toggle(effects.shaderOn,"발광");
                effects.shakeOn=GUILayout.Toggle(effects.shakeOn,"진동");
                effects.numbers=GUILayout.Toggle(effects.numbers,"숫자");
                effects.soundOn=GUILayout.Toggle(effects.soundOn,"추가음");
                GUILayout.EndHorizontal();
                GUILayout.Label($"입자 {effects.SparkCount}/300   연출 요소 {effects.Live}");
                GUILayout.BeginHorizontal();
                if(Key("0.25배"))labSpeed=.25f;
                if(Key("0.5배"))labSpeed=.5f;
                if(Key("1배"))labSpeed=1;
                GUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("단장 장비 프리셋",EditorStyles.boldLabel);
            for(int n=1;n<=3;n++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(SeriesLabels[n],GUILayout.Width(49));
                if(Key("크로니클 2")) LabPreset(n,5,2);
                if(Key("크로니클 4")) LabPreset(n,5,4);
                if(Key("마스터 4")) LabPreset(n,7,4);
                GUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox("2세트는 장갑과 신발입니다. 용사·예술가·검수 세트효과가 적용됩니다.",MessageType.Info);
            for(int i=0;i<4;i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(GuildState.Slots[i],GUILayout.Width(49));
                int series=EditorGUILayout.Popup(labIds[i]/10%10,SeriesLabels);
                int rank=4+EditorGUILayout.Popup(Math.Max(0,labIds[i]/100-4),GradeLabels);
                labIds[i]=series==0?0:rank*100+series*10+i;
                int max=series==0?0:EquipmentBalance.Current.maxFusion[rank-1];
                labFusion[i]=EditorGUILayout.IntSlider(Math.Min(max,labFusion[i]),0,max,GUILayout.Width(106));
                GUILayout.EndHorizontal();
            }
            labOption=EditorGUILayout.Popup("테스트 효과",labOption,new[]{"주력 스탯만","추가 공격 100%","흡혈 20%","회피 100%","첫 5초 공격력 +50%","체력 30% 이하 공격력 +50%","처치 회복 100","방어 관통 50%","등급별 옵션 추첨"});
            labMembers=EditorGUILayout.IntSlider("지원 단원 (Lv.10)",labMembers,0,4);
            labHealth=EditorGUILayout.IntSlider("적 체력 배수",labHealth,1,100);
            labSeed=EditorGUILayout.IntField("난수 시드",labSeed);
            GUILayout.BeginHorizontal();
            if(Key("장비 해제")) LabPreset(0,0,0);
            if(Key("설정 적용 · 처음부터")) StartLab();
            GUILayout.EndHorizontal();
            if(!labActive) { EditorGUILayout.HelpBox("프리셋이나 설정 적용을 누르면 실험을 시작합니다.",MessageType.None); return; }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("현재 착용 및 판정",EditorStyles.boldLabel);
            foreach(var item in preview.guild.items)
                GUILayout.Label($"{item.Definition.name}   +{item.fusion}   ·   옵션 {item.options.Length}줄");
            for(int i=1;i<=3;i++) GUILayout.Label(SetStatus(i));
            var art=run.artist;
            if(art.two!=0)
            {
                GUILayout.Label($"폭탄 {art.bombs.Count}개   폭발 {art.explosions}회   시체 폭발 {art.corpses}회   피해 {art.damage:0.##}");
                if(art.four==7)
                {
                    int goal=EquipmentBalance.Current.artThreshold;
                    GUILayout.Label($"걸작 {art.charges}/{goal}   낙하 중 {art.missiles.Count}발   착탄 {art.masterpieces}회");
                    if(Key("걸작 직전으로 설정")) art.charges=goal-1;
                }
            }
            var k=run.swordsman;
            if(k.two>0)
            {
                GUILayout.Label($"찌르기 {k.thrusts}회   폭풍 {k.storms}회   낙뢰 {k.bolts}회");
                GUILayout.Label($"다음 {(k.rotation==2?"폭풍":"찌르기")} {k.remaining/60d:0.00}초   낙뢰 잔여 {k.boltsLeft}회   피해 {k.damage:0.##}");
                if(Key("폭풍 직전으로 설정")) { k.rotation=2; k.remaining=1; k.boltsLeft=0; }
            }
            var set=run.heroSet;
            if (set.two>0)
            {
                GUILayout.Label($"섬광 {set.flashes}회   대섬광 {set.greatFlashes}회   누적 피해 {set.damage:0.##}");
                GUILayout.Label($"적중 {set.hits}/5   충전 {set.charges}/3   백야 {set.nights}회   남은 시간 {Math.Max(0,set.until-run.fightingTicks)/60d:0.00}초");
                if(set.four==7 && Key("백야 직전으로 설정")) {set.until=0;set.hits=4;set.charges=2;}
            }
            var hero=run.hero.stats;
            GUILayout.Label($"HP {hero.CurrentHP:0.#}/{hero.maxHP:0.#}    공격력 {hero.attackPower:0.#}    초당 {hero.attackSpeed:0.##}회");
            GUILayout.Label($"치명타 {hero.criticalChance:P1}   피해 {hero.criticalDamage:P1}    방어 {hero.defense:0.#}   강인함 {hero.toughness:0.#}");
            EditorGUILayout.Space();
            showGrowth=EditorGUILayout.Foldout(showGrowth,"장비 성장 실험 · 설정 적용 시 초기화",true);
            if(showGrowth) GrowthPanel();
            EditorGUILayout.LabelField($"교전 {run.wave+1}/{run.waves.Length}    {run.phase}    {run.combatTicks/60d:0.00}초",EditorStyles.boldLabel);
            GUILayout.BeginHorizontal();
            if(Key("이전")) Jump(Math.Max(0,run.wave-1));
            if(Key("교전 재시작")) Jump(run.wave);
            if(Key("다음")) Jump(Math.Min(run.waves.Length-1,run.wave+1));
            if(Key("마지막")) Jump(run.waves.Length-1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(Key(labSpeed==0?"재개":"정지")) labSpeed=labSpeed==0?1:0;
            if(Key("1틱")) {labSpeed=0;effects.stepTime+=1/60f;run.Advance(1);}
            if(Key("1초")) {labSpeed=0;effects.stepTime+=1;run.Advance(60);}
            if(Key("1배")) labSpeed=1;
            if(Key("4배")) labSpeed=4;
            GUILayout.EndHorizontal();
            using(new EditorGUI.DisabledScope(phase!=Phase.Fighting || GodMode))
            {
                GUILayout.BeginHorizontal();
                if(Key("HP 30%")) {hero.Restore();hero.TakeFixedDamage(hero.maxHP*.7);}
                if(Key("HP 회복")) hero.Restore();
                if(Key("적 방어 1000")) foreach(var m in run.Members)m.stats.defense=1000;
                GUILayout.EndHorizontal();
                void Fire(AttackKind kind,double power,int target,int count=1)
                {
                    run.Schedule(new CombatPulse { kind=kind,coefficient=power,target=target,remaining=1,interval=30,count=count });
                    if(labSpeed==0)run.Advance(1);
                }
                GUILayout.BeginHorizontal();
                if(Key("단일 100%"))Fire(AttackKind.Special,1,run.front);
                if(Key("범위 30%"))Fire(AttackKind.Area,.3,run.front);
                if(Key("지속 5×4"))Fire(AttackKind.Periodic,5,run.front,4);
                if(Key("피격 20×4"))Fire(AttackKind.Periodic,20,-1,4);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label($"속도 {labSpeed}배    피해 {dealt:0.##}    회복 {recovered:0.##}    처치 {kills}");
            foreach(var h in recent)
                GUILayout.Label($"{h.tick/60d:0.00}s   {h.kind}   {h.source} → {h.target}   {(h.dodged?"회피":h.damage.ToString("0.##"))} {(h.critical?"치명타":"")}  +{h.recovered:0.##}");
        }

        internal bool LabReady => LabScene && run!=null && owner==preview;
    }
}
#endif
