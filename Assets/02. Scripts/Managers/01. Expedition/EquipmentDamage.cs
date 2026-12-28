using System;
using UnityEngine;

namespace Expedition
{
    public sealed class EquipmentDamage : ScriptableObject
    {
        [Serializable]
        public struct RankPercent
        {
            [InspectorName("크로니클 (%)"), Min(0)] public double chronicle;
            [InspectorName("신화 (%)"), Min(0)] public double myth;
            [InspectorName("마스터 (%)"), Min(0)] public double master;

            public double ForRank(int rank) => (rank switch
            {
                5 => chronicle,
                6 => myth,
                7 => master,
                _ => throw new ArgumentOutOfRangeException(nameof(rank))
            }) / 100d;

            public bool Valid => IsPercent(chronicle) && IsPercent(myth) && IsPercent(master);
        }

        [Header("검수 · 공격력 대비 (%)")]
        [InspectorName("찌르기")] public RankPercent thrust;
        [InspectorName("폭풍 (3스택)")] public RankPercent storm;
        [InspectorName("숙련도 보정"), Tooltip("찌르기와 폭풍의 2세트·4세트 등급 차이를 보정합니다.")]
        public RankPercent mastery;
        [SerializeField, InspectorName("낙뢰 1회 (%)"), Min(0)] double boltPercent;
        public double BoltPower => boltPercent / 100d;

        [Header("예술가 · 공격력 대비 (%)")]
        [InspectorName("기본 폭발")] public RankPercent explosion;
        [InspectorName("시체 폭발")] public RankPercent corpse;
        [SerializeField, InspectorName("걸작 (%)"), Min(0)] double masterpiecePercent;
        public double Masterpiece => masterpiecePercent / 100d;

        [Header("용사 · 공격력 대비 (%)")]
        [InspectorName("섬광")] public RankPercent flash;
        [InspectorName("대섬광")] public RankPercent greatFlash;

        static bool IsPercent(double value) => value >= 0 && !double.IsInfinity(value);

        public void Validate()
        {
            if (!thrust.Valid || !storm.Valid || !mastery.Valid || !IsPercent(boltPercent) ||
                !explosion.Valid || !corpse.Valid || !IsPercent(masterpiecePercent) ||
                !flash.Valid || !greatFlash.Valid)
                throw new InvalidOperationException("장비 세트 계수는 0 이상의 유한한 값이어야 합니다.");
        }
    }
}
