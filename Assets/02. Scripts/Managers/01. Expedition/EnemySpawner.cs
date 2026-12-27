using System;
using System.Collections.Generic;
using UnityEngine;

namespace Expedition
{
    [DisallowMultipleComponent]
    public sealed class EnemySpawner : MonoBehaviour
    {
        [SerializeField] private Enemy placedEnemy;
        [SerializeField] private Enemy placedPrefab;

        // Reserve the peak simultaneous count, independent of the number of waves.
        private Dictionary<Enemy, List<Enemy>> pool = new();
        private readonly List<Enemy> active = new();
        public IReadOnlyList<Enemy> Active => active;
        public int Capacity { get; private set; }
        private int groupIndex, spawnedInGroup;
        private Quaternion rotation;
        public ExpeditionLevel CurrentLevel { get; private set; }
        public bool HasNext => CurrentLevel && groupIndex < CurrentLevel.GroupCount + (CurrentLevel.FinalBoss ? 1 : 0);
        public Vector3 StartPosition { get; private set; }

        public void LoadLevel(ExpeditionLevel level)
        {
            if (!level || !level.IsValid())
                throw new ArgumentException("Each level needs ordered enemy prefabs with positive counts.", nameof(level));
            if (!placedEnemy || !placedPrefab)
                throw new InvalidOperationException("Assign the placed enemy and its prefab.");

            if (!CurrentLevel)
            {
                StartPosition = placedEnemy.transform.localPosition;
                rotation = placedEnemy.transform.localRotation;
                placedEnemy.gameObject.SetActive(false);
            }

            Rewind();
            var prepared = new Dictionary<Enemy, List<Enemy>>();
            Capacity = 1;
            void Reserve(Enemy prefab, int count)
            {
                if (!prepared.TryGetValue(prefab, out var list))
                    prepared.Add(prefab, list = new List<Enemy>(count));
                pool.TryGetValue(prefab, out var previous);
                while (list.Count < count)
                {
                    if (previous != null && list.Count < previous.Count) list.Add(previous[list.Count]);
                    else list.Add(EnemyFactory.Create(prefab, placedPrefab, placedEnemy, StartPosition, rotation, list.Count == 0));
                }
            }

            for (int i = 0; i < level.GroupCount; i++)
            {
                var group = level[i];
                int count = group.together ? group.count : 1;
                Reserve(group.prefab, count);
                if (group.companion) Reserve(group.companion, group.companion == group.prefab ? count + 1 : 1);
                Capacity = Mathf.Max(Capacity, count + (group.companion ? 1 : 0));
            }
            if(level.EscortCount>0)
            {
                Reserve(level.Escort,level.EscortCount);
                Capacity=Mathf.Max(Capacity,level.EscortCount+1);
            }
            if (level.FinalBoss) Reserve(level.FinalBoss, 1);
            foreach (var entry in pool)
            {
                int kept = prepared.TryGetValue(entry.Key, out var list) ? list.Count : 0;
                for (int i = kept; i < entry.Value.Count; i++)
                    if (entry.Value[i] != placedEnemy) Destroy(entry.Value[i].gameObject);
            }
            if (active.Capacity < Capacity) active.Capacity = Capacity;
            pool = prepared;
            CurrentLevel = level;
        }

        public void Rewind()
        {
            Release();
            groupIndex = spawnedInGroup = 0;
        }

        public Enemy SpawnNext(float delay)
        {
            if (active.Count != 0 || !HasNext)
                throw new InvalidOperationException("Release the wave and check HasNext before spawning.");

            if (groupIndex == CurrentLevel.GroupCount)
            {
                Spawn(CurrentLevel.FinalBoss, 0, delay);
                for(int i=0;i<CurrentLevel.EscortCount;i++) Spawn(CurrentLevel.Escort,i,delay);
                groupIndex++;
            }
            else
            {
                var group = CurrentLevel[groupIndex];
                int size = group.together ? group.count : 1;
                for (int i = 0; i < size; i++) Spawn(group.prefab, i, delay);
                if (group.companion) Spawn(group.companion, group.companion == group.prefab ? size : 0, delay);
                spawnedInGroup += size;
                if (spawnedInGroup >= group.count)
                {
                    spawnedInGroup = 0;
                    groupIndex++;
                }
            }
            return active[0];
        }

        private void Spawn(Enemy prefab, int slot, float delay)
        {
            var instance = pool[prefab][slot];
            instance.gameObject.SetActive(true);
            instance.ResetRound(delay);
            active.Add(instance);
        }

        public void ReleaseFront()
        {
            active[0].gameObject.SetActive(false);
            active.RemoveAt(0);
        }

        public void Release()
        {
            foreach (var instance in active) instance.gameObject.SetActive(false);
            active.Clear();
        }
    }

    internal static class EnemyFactory
    {
        public static Enemy Create(Enemy prefab, Enemy placedPrefab, Enemy placed,
            Vector3 startPosition, Quaternion rotation, bool usePlaced)
        {
            if (usePlaced && prefab == placedPrefab) return placed;
            var parent = placed.transform.parent;
            var position = parent ? parent.TransformPoint(startPosition) : startPosition;
            var enemy = UnityEngine.Object.Instantiate(prefab, position, parent ? parent.rotation * rotation : rotation, parent);
            enemy.transform.localScale = placed.transform.localScale;
            enemy.gameObject.SetActive(false);
            return enemy;
        }
    }
}
