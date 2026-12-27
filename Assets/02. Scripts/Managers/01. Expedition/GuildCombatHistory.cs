using UnityEngine;
using UnityEngine.UI;

namespace Expedition
{
    public sealed partial class GuildMenu
    {
        Text latestHit, heroStatus;
        void SetDisplay()
        {
            var s=Run.heroSet;
            var k=Run.swordsman;
            var a=Run.artist;
            if (s.two==0 && k.two==0 && a.two==0) return;
            if (!heroStatus)
            {
                Box(page,18,308,684,58,Ink);
                Box(page,18,308,5,58,Gold);
                heroStatus=Label("",32,308,654,58,23,Gold);
            }
            if(a.two!=0)
            {
                string mix=s.two!=0?$"용사 {Grade(s.two)} 2세트   ":k.two!=0?$"검수 {Grade(k.two)} 2세트   ":"";
                string rank=a.four==0?"":$"   {Grade(a.four)} 4세트";
                string art=a.four!=7?"":a.missiles.Count>0?$"   걸작 {(a.missiles[0]-Run.fightingTicks)/60d:0.0}초":
                    $"   걸작 {a.charges}/{EquipmentBalance.Current.artThreshold}";
                heroStatus.color=Hex("FFBC64");
                heroStatus.text=mix+$"예술가 {Grade(a.two)} 2세트{rank}   |   폭탄 {a.bombs.Count}개{art}";
                return;
            }
            if(k.two!=0)
            {
                string next=k.rotation==2?"폭풍":"찌르기";
                string info=k.boltsLeft>0?$"오기조원  ·  낙뢰 {k.boltsLeft}회":$"{next}  {k.remaining/60d:0.0}초";
                string other=s.two==0?"":$"용사 {Grade(s.two)} 2세트   ";
                heroStatus.color=Hex("91E6FF");
                heroStatus.text=other+$"검수 {Grade(k.two)} 2세트"+(k.four==0?"":$"   {Grade(k.four)} 4세트")+"   |   "+info;
                return;
            }
            long left=s.until-Run.fightingTicks;
            string state=left>0 ? $"백야   {left/60d:0.0}초" : s.four==0 ? "섬광" :
                $"적중 {s.hits}/5"+(s.four==7?$"   ·   대섬광 {s.charges}/3":"");
            heroStatus.text=$"용사  {Grade(s.two)} 2세트"+(s.four==0?"":$"   {Grade(s.four)} 4세트")+"     |     "+state;
        }

        static string ActorName(int index) => index >= 0 ? $"적 {index+1}" :
            index == -1 ? "단장" : GuildState.Names[-2-index];

        static string EventName(CombatHit h)
        {
            if (h.dodged) return "회피";
            string type = h.kind switch
            {
                AttackKind.Explosion => "폭발",
                AttackKind.Corpse => "시체 폭발",
                AttackKind.Masterpiece => "걸작",
                AttackKind.Thrust => "뇌천 · 찌르기",
                AttackKind.Storm => "뇌천 · 폭풍",
                AttackKind.Lightning => "오기조원 · 낙뢰",
                AttackKind.Flash => "섬광",
                AttackKind.GreatFlash => "대섬광",
                AttackKind.Special => "특수 공격",
                AttackKind.Area => "범위 공격",
                AttackKind.Periodic => "지속 피해",
                AttackKind.Additional => "추가 공격",
                _ => h.first ? "첫 공격" : "일반 공격"
            };
            return h.critical ? type + " · 치명타" : type;
        }

        static string Describe(CombatHit h)
        {
            var detail = h.dodged ? $"{ActorName(h.target)}  회피" :
                $"{ActorName(h.source)}   {EventName(h)}   {h.damage:0.##}";
            if (h.recovered > 0) detail += $"    회복 +{h.recovered:0.##}";
            if (h.killed) detail += h.cleared ? "    섬멸" : "    처치";
            return detail;
        }

        void CombatHistory()
        {
            // Snapshot the last six hits. The running simulation is never paused by the panel.
            Box(page,0,110,720,1045,Ink).raycastTarget = true;
            Label("전투 기록",24,131,440,76,34,White,Left);
            ButtonAt("닫기",558,136,138,66,()=>Show(0));
            Label($"{battle.LevelIndex+1}모험지   ·   기록을 연 시점의 누적 수치",24,207,670,46,22,Muted,Left);
            void Card(int x,string title,string value,Color color)
            {
                Box(page,x,273,216,128,Panel);
                Box(page,x,273,216,4,color);
                Label(title,x+8,286,200,44,21,Muted);
                Label(value,x+8,331,200,54,31,color);
            }
            Card(24,"가한 피해",battle.dealt.ToString("#,0.##"),Gold);
            Card(252,"적중·회피 회복",battle.recovered.ToString("0.##"),Mint);
            Card(480,"처치",battle.kills.ToString("N0"),White);
            Label("최근 전투",24,424,332,52,26,White,Left);
            Label("최근 6건  ·  최신순",369,424,327,52,21,Muted,Right);
            if (battle.recent.Count==0) Label("아직 전투 기록이 없습니다.",24,600,672,100,25,Muted);
            int y=490;
            for (int i=battle.recent.Count-1;i>=0;i--,y+=104)
            {
                var hit = battle.recent[i];
                Color tint = hit.dodged ? Mint : hit.source >= 0 ? Coral : hit.critical ? Gold : White;
                Box(page,24,y,672,94,Panel);
                Box(page,24,y,4,94,tint);
                Label($"{hit.wave+1}교전   {hit.tick/60d:0.00}초     {ActorName(hit.source)} → {ActorName(hit.target)}",
                    44,y+4,440,39,19,Muted,Left);
                Label(EventName(hit)+(hit.cleared ? " · 섬멸" : hit.killed ? " · 처치" : ""),44,y+43,420,44,23,tint,Left);
                Label($"{hit.damage:0.##} 피해",468,y+6,206,42,23,tint,Right);
                if (hit.recovered>0) Label($"+{hit.recovered:0.##} 회복",468,y+45,206,40,21,Mint,Right);
            }
        }
    }
}
