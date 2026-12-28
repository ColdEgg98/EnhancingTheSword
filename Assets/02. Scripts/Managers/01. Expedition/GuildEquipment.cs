using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using static Expedition.GuildState;

namespace Expedition
{
    public sealed partial class GuildMenu
    {
        GuildEquipmentArt equipmentArt;
        GuildEquipmentArt Gear => equipmentArt ? equipmentArt :
            equipmentArt = Resources.Load<GuildEquipmentArt>("GuildEquipmentArt");
        bool EquipmentOverview => tab == 1 && slot < 0;
        static readonly Color Brown = Hex("401D0D"), StatInk = Hex("201911");

        static Image Paper(Transform parent, Sprite sprite, float x, float y, float width, float height)
        {
            var image = Box(parent,x,y,width,height,Color.white);
            image.name = sprite.name;
            image.sprite = sprite;
            if (sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        Text Print(string text, float x, float y, float w, float h, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var label = Label(text,x,y,w,h,size,color,alignment);
            label.font = campFonts[1].font;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }

        void Equipment()
        {
            var a = Gear;
            float extra = Mathf.Max(0, (bounds.height / sheet.localScale.y - 1280) / 2);
            float top = -extra, bottom = 1280 + extra;
            float slotsY = bottom - 750;
            float skyY = top + 98, skyHeight = slotsY - skyY - 22;
            Paper(page,a.MapPaper,0,slotsY-14,720,764);
            var sky = Node(page,"Valley",0,skyY,720,skyHeight).gameObject.AddComponent<RawImage>();
            sky.texture = a.Valley.texture;
            sky.raycastTarget = false;
            float visible = 360f / skyHeight;
            sky.uvRect = new Rect((1-visible)*.5f,0,visible,1);
            sky.gameObject.AddComponent<RectMask2D>();
            var captain = Node(sky.transform,"Captain",0,0,1,1).gameObject.AddComponent<RawImage>();
            float size = Mathf.Min(560,skyHeight*1.06f);
            captain.rectTransform.sizeDelta = Vector2.one*size;
            captain.rectTransform.anchoredPosition = new Vector2(360-size*.49f,size*.948f-skyHeight);
            captain.texture = a.captain;
            captain.raycastTarget = false;
            var seam = Paper(page,a.Stitch,0,slotsY-22,720,14);
            seam.type = Image.Type.Tiled;

            Paper(page,a.Header,0,top,720,100);
            campFlag = Paper(page,a.Flag,16,top+6,88,88).rectTransform;
            Print("장비 관리",119,top,230,100,42,Brown,TextAnchor.MiddleLeft);
            Paper(page,a.Mountain,309,top+28,236,59).color = new Color(1,1,1,.68f);
            var back = CampButton("복귀",562,(int)top+20,138,60,Close);
            back.GetComponent<Button>().targetGraphic = Paper(back,a.ReturnFrame,0,0,138,60);
            Paper(back,a.BackArrow,14,16,28,28);
            Print("복귀",606,top+20,80,60,29,Brown);
            coinTarget = null;

            int[] order = {0,1,4,2,3};
            for (int i=0;i<order.Length;i++) DrawEquipmentSlot(order[i],14+i*140,Mathf.RoundToInt(slotsY));
            EquipmentStats(slotsY+184);
            CampFoot(Mathf.RoundToInt(extra));
            report.rectTransform.anchoredPosition = new Vector2(14,-skyY-12);
            report.color = White;
            var sets = Enumerable.Range(1,3).Where(i => State.SetRank(i,2) > 0)
                .Select(i => new[]{"","용사","예술가","검수"}[i] + (State.SetRank(i,4) > 0 ? " 4세트" : " 2세트"));
            Print(string.Join(" · ",sets),14,skyY+60,692,42,24,White);
        }

        void GearIcon(Transform parent, int part, Weapon weapon, bool empty, float x, float y, float size)
        {
            if (part == 4)
            {
                if (weapon == null) { Icon(parent,part,x,y,size,true); return; }
                var sword = Box(parent,x,y,size,size,Color.clear);
                sword.preserveAspect = true;
                game.aAResourceManager.SetSpriteAsync(weapon,sword).Forget();
                return;
            }
            var sprite = part switch { 0 => Gear.Helmet, 1 => Gear.Gloves, 2 => Gear.Armor, _ => Gear.Boots };
            var icon = Paper(parent,sprite,x,y,size,size);
            if (empty) icon.color = new Color(.63f,.57f,.5f,.38f);
        }

        void DrawEquipmentSlot(int part, int x, int y)
        {
            var weapon = part==4 ? EquippedSword : null;
            int rank = part==4 ? (weapon==null ? 0 : Mathf.Min(7,(int)weapon.Rarity+1)) : State.RankAt(part);
            var root = CampButton(Slots[part],x,y,132,148,()=>Show(1,part));
            root.GetComponent<Button>().targetGraphic = Paper(root,Gear.SlotPaper,0,0,132,148);
            if (rank>1) Paper(root,Gear.RarityOutline,0,0,132,148).color = Tint(rank);
            Paper(root,Gear.MetalCorners,0,0,132,148);
            GearIcon(root,part,weapon,rank==0,20,7,92);
            Color ink = rank<=1 ? Brown : Tint(rank)*new Color(.45f,.45f,.45f,1);
            Print(rank==0 ? "+" : Grade(rank),x+5,y+95,122,42,rank==0?36:25,ink);
        }

        void EquipmentStats(float y)
        {
            var a = Gear;
            var s = Run.hero.stats;
            double score = Rating(s) + Run.allies.Sum(ally => Rating(ally.stats));
            Box(page,18,y-10,684,2,Brown);
            Paper(page,a.Panel,4,y,712,296);
            Paper(page,a.Ribbon,208,y-39,304,76);
            Print("스테이터스",267,y-33,186,58,28,White);
            Box(page,28,y+155,664,1,new Color(.48f,.21f,.04f,.35f));
            void Cell(int index, Sprite icon, string title, string value, string hint=null)
            {
                int x=20+344*(index%2);
                float row=y+24+63*(index/2)+(index>=4?12:0);
                var cell=Paper(page,a.StatCell,x,row,336,59);
                Paper(page,icon,x+14,row+5,48,48);
                Print(title,x+74,row,155,59,24,StatInk,TextAnchor.MiddleLeft);
                Print(value,x+221,row,101,59,26,StatInk,TextAnchor.MiddleRight);
                if (hint==null) return;
                Paper(page,a.Info,x+155,row+16,26,26);
                cell.raycastTarget=true;
                var button=cell.gameObject.AddComponent<Button>();
                button.targetGraphic=cell;
                button.onClick.AddListener(()=>Notify(hint));
            }
            Cell(0,a.HP,"최대 HP",$"{s.maxHP:N0}");
            Cell(1,a.Defense,"방어력",$"{s.defense:N0}","방어력이 높을수록 받는 피해 비율이 줄어듭니다.");
            Cell(2,a.Toughness,"강인함",$"{s.toughness:N0}","방어력 적용 후 피해를 고정 수치만큼 줄입니다.");
            Cell(3,a.Range,"사정거리",$"{Run.hero.range}");
            Cell(4,a.Attack,"공격력",$"{s.attackPower:N0}");
            Cell(5,a.AttackSpeed,"공격 속도",$"{s.attackSpeed:0.##}/초");
            Cell(6,a.CritChance,"치명타 확률",$"{s.criticalChance*100:0.#}%");
            Cell(7,a.CritDamage,"치명타 피해",$"{s.criticalDamage*100:0.#}%");
            Paper(page,a.PowerPlate,28,y+304,664,68);
            var left = Paper(page,a.Laurel,163,y+311,54,54);
            left.rectTransform.localScale = new Vector3(-1,1,1);
            Paper(page,a.Laurel,557,y+311,54,54);
            Print($"종합 전투력 {score:0}",168,y+304,384,68,35,Brown);
        }
    }
}

