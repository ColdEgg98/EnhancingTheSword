using UnityEngine;

namespace Expedition
{
    [CreateAssetMenu(menuName = "Expedition/Level", fileName = "ExpeditionLevel")]
    public sealed class ExpeditionLevel : ScriptableObject
    {
        [System.Serializable]
        public struct Encounter
        {
            public Enemy prefab;
            [Min(1)] public int count;
            [Tooltip("Spawn the count together. Otherwise each enemy is a separate fight.")]
            public bool together;
            [Tooltip("Optional additional enemy in the same wave.")]
            public Enemy companion;
        }

        [SerializeField] private Encounter[] encounters = { new Encounter { count = 1 } };

        [SerializeField] private BossEnemy finalBoss;
        [SerializeField, Min(0)] private int recoveryBetweenWaves;
        [SerializeField] private Enemy escort;
        [SerializeField, Min(0)] private int escortCount;
        public Enemy Escort => escort;
        public int EscortCount => escortCount;
        public BossEnemy FinalBoss => finalBoss;
        public int RecoveryBetweenWaves => recoveryBetweenWaves;
        public int GroupCount => encounters.Length;
        public Encounter this[int index] => encounters[index];

        public bool IsValid()
        {
            if (encounters == null || (encounters.Length == 0 && !finalBoss)) return false;
            if (escortCount<0 || escortCount>0 && (!finalBoss || !escort || escort is BossEnemy || escort.gameObject.scene.IsValid())) return false;
            if (finalBoss && finalBoss.gameObject.scene.IsValid()) return false;
            foreach (var group in encounters)
            {
                if (!group.prefab || group.prefab is BossEnemy || group.prefab.gameObject.scene.IsValid() || group.count < 1)
                    return false;
                if (group.companion && (!group.together || group.companion is BossEnemy ||
                    group.companion.gameObject.scene.IsValid())) return false;
            }
            return true;
        }
    }
}
