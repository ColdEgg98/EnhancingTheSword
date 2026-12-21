using UnityEngine;

namespace Expedition
{
    [CreateAssetMenu(menuName = "Expedition/Shadow Profile")]
    public sealed class ShadowProfile : ScriptableObject
    {
        public Sprite ellipse;
        [Min(0.01f)] public float width = 0.8f;
        public float center;
        public Color diffuse = new Color32(41, 33, 63, 70);
        public Color contact = new Color32(33, 23, 46, 130);
        [Range(-1, 1)] public float attackDirection;
        [Min(0)] public float wheelSpacing;
        public bool squashOnLanding;
    }
}
