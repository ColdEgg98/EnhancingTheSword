using System;
using System.Linq;
using UnityEngine;
using static Expedition.GuildState;

namespace Expedition
{
    public sealed partial class GuildMenu
    {
        const TextAnchor Left = TextAnchor.MiddleLeft, Right = TextAnchor.MiddleRight;
        static readonly Color Selected = Hex("273F50"), Coral = Hex("FF988D");

        void Growth(long uid, bool roll = false, int offset = 0, long selected = 0)
        {
            var target = State.Item(uid);
            if (target == null || State.pendingRoll != null) { Show(1); return; }
            until = 0;
            DrawPage(1,(int)target.Definition.Slot,pageIndex,()=>GrowthBody(target,roll,offset,selected));
        }

        void GrowthBody(EquipmentItem target, bool roll, int offset, long selected, int inherited = 0)
        {
            long uid = target.uid;
            int part = (int)target.Definition.Slot;
            ButtonAt("목록",22,132,116,64,()=>Show(1,part,pageIndex));
            Label("장비 성장",160,126,400,74,34,White);
            Label($"재각인석  {State.stones:N0}",510,128,186,70,22,Mint,Right);
            int rank = target.Definition.Rank;
            Box(page,22,218,676,148,Panel);
            Box(page,22,218,5,148,Tint(rank));
            Icon(page,part,42,241,98);
            Label(ItemTitle(target),160,230,514,48,28,Tint(rank),Left);
            Label(Bonus(target),160,277,510,40,22,White,Left);
            Label($"#{uid}    {(State.equipped[part]==uid ? "착용 중" : "보유 중")}    ·    부가효과 {target.options.Length}줄",
                160,317,510,37,20,Muted,Left);
            ButtonAt("제련",22,386,333,70,()=>Growth(uid),!roll);
            ButtonAt("재각인",365,386,333,70,()=>Growth(uid,true),roll);
            if (roll) RollPreview(target);
            else RefinePreview(target,offset,selected,inherited);
        }

        void RefinePreview(EquipmentItem target, int offset, long selected, int inherited)
        {
            int rank = target.Definition.Rank;
            long uid = target.uid;
            if (rank == 7)
            {
                Label("마스터   ·   최종 등급",24,473,672,64,28,Gold);
                for (int i=0;i<target.options.Length;i++)
                {
                    int rowY = 552 + 86*i;
                    Box(page,24,rowY,672,82,Panel);
                    bool added = inherited > 0 && i >= inherited;
                    Label(inherited == 0 ? $"{i+1}" : added ? "신규" : "승계",34,rowY,52,82,20,added ? Mint : Muted);
                    if (added) Box(page,24,rowY,4,82,Mint);
                    OptionLine(target.options[i],rank,96,rowY,574);
                }
                Label("제련을 완료했습니다. 재각인으로 부가효과를 바꿀 수 있습니다.",22,994,676,70,22,Muted);
                return;
            }
            bool up = Transcending(target);
            string action = up ? "초월" : "융합";
            string result;
            if (up) result = Grade(rank+1) + (target.Definition.Series == EquipmentSeries.None ? "  ·  종류 무작위" : "  ·  시리즈 유지");
            else
            {
                var next = target.Copy();
                next.fusion++;
                result = $"+{next.fusion}   {Bonus(next)}";
            }
            Label(action+" 성공 시",24,473,160,45,24,Muted,Left);
            Label(result,182,473,512,45,24,White,Right);
            decimal rate = State.Rate(target);
            Label($"성공률   {rate:0.######}%",24,526,338,48,29,Mint,Left);
            Label(up ? $"보유 정수   {State.Essence(target):0.######}" : "실패 시 대상 유지",340,526,354,48,23,Muted,Right);
            Box(page,24,587,672,9,Rim);
            Box(page,24,587,(float)rate*6.72f,9,Mint);
            var candidates = State.items.Where(x=>State.Eligible(target,x)).OrderBy(x=>x.fusion).ThenBy(x=>x.uid).ToArray();
            int pages = Math.Max(1,(candidates.Length+2)/3);
            offset = Math.Min(offset,pages-1);
            Label("재료 선택",24,616,176,56,26,White,Left);
            Label(up && target.fusion > 0 ? $"동일 부위·등급  +{target.fusion} 필요" : "동일 부위·등급",179,616,278,56,20,Muted,Left);
            ButtonAt("이전",464,620,76,52,()=>Growth(uid,false,offset-1),false,offset>0);
            Label($"{offset+1}/{pages}",540,620,80,52,21,Muted);
            ButtonAt("다음",620,620,76,52,()=>Growth(uid,false,offset+1),false,offset+1<pages);
            int y = 689;
            foreach (var item in candidates.Skip(offset*3).Take(3))
            {
                bool chosen = item.uid == selected;
                var row = ButtonAt("",24,y,672,72,()=>Growth(uid,false,offset,item.uid));
                row.name = "재료 #"+item.uid;
                if (chosen)
                {
                    Box(page,24,y,672,72,Selected);
                    Box(page,24,y,5,72,Mint);
                }
                Label($"#{item.uid}",42,y,86,72,20,Muted,Left);
                Label(ItemTitle(item),130,y,420,72,23,Tint(rank),Left);
                Label(chosen ? "선택됨" : "선택",552,y,122,72,22,chosen?Mint:Muted);
                y+=81;
            }
            if (candidates.Length==0)
            {
                Label("사용할 수 있는 재료가 없습니다.",24,726,672,66,27,White);
                Label("착용하거나 잠근 장비는 재료로 쓸 수 없습니다.",24,793,672,50,22,Muted);
            }
            bool ready = candidates.Any(x=>x.uid==selected);
            Label(ready ? $"성공 여부와 관계없이 재료 #{selected} 장비가 사라집니다." : "재료의 부가효과는 승계되지 않습니다.",
                20,929,680,52,22,ready?Coral:Muted);
            ButtonAt(action+"하기",24,987,672,82,()=>
            {
                if (!State.Eligible(State.Item(uid),State.Item(selected))) return;
                bool success = false;
                if (!Commit(0,g=>success=g.Refine(uid,selected),State.equipped.Contains(uid),uid)) return;
                var current = State.Item(uid);
                if (success && up && current.Definition.Rank == 7)
                {
                    until = 0;
                    DrawPage(1,slot,pageIndex,()=>GrowthBody(current,false,0,0,target.options.Length));
                }
                else Growth(uid);
                Notify(success ? $"{action} 성공   ·   {ItemTitle(current)}" :
                    up ? $"초월 실패   ·   다음 성공률 {State.TranscendRate(current):0.######}%" : "융합 실패   ·   대상 장비 유지");
            },ready,ready);
        }

        void OptionLine(int packed, int rank, int x, int y, int width)
        {
            var b = EquipmentBalance.Current;
            var option = b.Decode(packed);
            int q = EquipmentBalance.Quality(packed);
            string unit = option.unit == "고정" ? "" : option.unit;
            string duration = option.effect is EquipmentEffect.StartAttack or EquipmentEffect.StartDefense
                ? $"  {b.Duration(rank,q):0.####}초" : "";
            Label(option.name,x,y,width,42,22,White,Left);
            Label($"+{option.Value(rank,q):0.##}{unit}{duration}",x,y+41,width*.55f,41,23,Hex(b.Color(q)),Left);
            Label($"품질 {q/100d:0.##}%",x+width*.55f,y+41,width*.45f,41,18,Muted,Right);
        }

        void RollPreview(EquipmentItem target)
        {
            int cost = target.options.Length;
            if (cost==0)
            {
                Label("레어 등급부터 재각인할 수 있습니다.",24,604,672,74,28,Muted);
                return;
            }
            for (int i=0;i<cost;i++)
            {
                int y = 474 + 89*i;
                Box(page,24,y,672,85,Panel);
                OptionLine(target.options[i],target.Definition.Rank,46,y,628);
            }
            Label("전체 옵션을 다시 뽑습니다. 기존 유지 시에도 재각인석은 소모됩니다.",20,925,680,56,21,Muted);
            bool enough = State.stones >= cost;
            ButtonAt(enough ? $"재각인하기   ·   재각인석 {cost}개" : $"재각인석 {cost-State.stones}개 부족",24,987,672,82,()=>
            {
                if (State.pendingRoll != null || State.stones < cost) return;
                if (Commit(0,g=>g.BeginRoll(target.uid),false,target.uid)) { until=0; Show(1); }
            },enough,enough);
        }

        void CompareRoll()
        {
            var pending = State.pendingRoll;
            var item = State.Item(pending.uid);
            if (item == null)
            {
                Label($"장비 #{pending.uid} 복구 필요\n재각인 결과를 보관 중입니다.",26,430,668,220,29,Gold);
                return;
            }
            int rank = item.Definition.Rank;
            Label("재각인 결과",24,132,672,68,35,White);
            Label(ItemTitle(item)+$"   #{item.uid}",24,203,672,56,26,Tint(rank));
            for (int col=0;col<2;col++)
            {
                bool replace = col==1;
                int x = 20+346*col;
                Color accent = replace ? Mint : Gold;
                Box(page,x,282,334,65,replace ? Selected : Panel);
                Box(page,x,282,334,4,accent);
                Label(replace ? "신규 옵션" : "기존 옵션",x,285,334,62,26,accent);
                var values = replace ? pending.options : item.options;
                for(int i=0;i<values.Length;i++)
                {
                    int y=356+108*i;
                    Box(page,x,y,334,101,Panel);
                    OptionLine(values[i],rank,x+14,y+8,306);
                }
                ButtonAt(replace ? "신규 적용" : "기존 유지",x,984,334,84,()=>
                {
                    if (State.pendingRoll != pending) return;
                    if (!Commit(0,g=>g.FinishRoll(item.uid,replace),replace && State.equipped.Contains(item.uid),item.uid)) return;
                    Growth(item.uid,true);
                    Notify(replace ? "새 부가효과를 적용했습니다." : "기존 부가효과를 유지했습니다.");
                },replace);
            }
            Label($"두 결과 중 하나를 선택하세요.   ·   남은 재각인석 {State.stones}개",20,909,680,58,22,Muted);
        }
    }
}
