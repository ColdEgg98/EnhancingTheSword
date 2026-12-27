using UnityEngine;

namespace Expedition
{
    public sealed class GuildEquipmentArt : ScriptableObject
    {
        public Texture2D captain;
        public Sprite Header, Flag, Mountain, ReturnFrame, BackArrow, Valley, MapPaper, Stitch;
        public Sprite SlotPaper, RarityOutline, MetalCorners, Helmet, Gloves, Armor, Boots;
        public Sprite Panel, StatCell, Ribbon, Info, PowerPlate, Laurel;
        public Sprite HP, Defense, Toughness, Range, Attack, AttackSpeed, CritChance, CritDamage;
    }
}
