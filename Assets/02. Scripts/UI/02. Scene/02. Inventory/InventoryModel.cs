using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

public enum EInvenCategory { Weapon, Item }

public abstract class InventoryModel
{
    public abstract EInvenCategory Category { get; }
    public abstract bool PreserveAspect { get; }   // 기존 !isWeaponCategory
    public abstract bool CanReorder { get; }       // 드래그 스왑 허용 여부

    public List<IViewable> CurrentItems { get; protected set; } = new();

    public abstract void RefreshItems();
    public abstract void OnSlotSelected(int index);           // 무기=선택, 재료=사용

    // 원본 컬렉션이 바뀌면 방출 → Presenter가 해당 탭을 dirty로 표시
    public abstract IObservable<Unit> ObserveChanged();

    // 순서 교환 성공 시 true (성공한 경우에만 뷰에서 스프라이트를 교환)
    public virtual bool Reorder(int origin, int target) => false;

    // ReactiveCollection의 모든 변경(추가/삭제/치환/이동/리셋)을 하나로 병합
    protected static IObservable<Unit> ObserveAnyChange<T>(ReactiveCollection<T> c)
        => Observable.Merge(
            c.ObserveAdd().AsUnitObservable(),
            c.ObserveRemove().AsUnitObservable(),
            c.ObserveReplace().AsUnitObservable(),
            c.ObserveMove().AsUnitObservable(),
            c.ObserveReset().AsUnitObservable());
}

public class WeaponInventoryModel : InventoryModel
{
    internal const int SlotCount = 20;

    public override EInvenCategory Category => EInvenCategory.Weapon;
    public override bool PreserveAspect => false;
    public override bool CanReorder => true;

    // myWeapons는 ReactiveCollection<Weapon>
    private ReactiveCollection<Weapon> Source => GameManager.Instance.currentData.myWeapons;

    public override void RefreshItems()
        => CurrentItems = Source.OfType<IViewable>().ToList();

    public override void OnSlotSelected(int index)
    {
        if (index == 0 && GameManager.Instance.currentData.soulWeapon?.waiting == true)
        {
            GameManager.Instance.ShowNotice("부활을 기다리고 있습니다.");
            GameManager.Instance.soundManager.PlayFixedPitchSFX("SoulWaiting");
            return;
        }
        Debug.Log($"인덱스 변경 {GameManager.Instance.selectWeaponIndex.Value} -> {index}");
        var game = GameManager.Instance;
        var selected = Source[index];
        if (game.currentData.traitRuntime.targetId != selected.InstanceId &&
            !game.traitService.TrySaveAction(() =>
            {
                game.selectWeaponIndex.Value = index;
                game.currentWeapon.Value = selected;
                game.currentData.traitRuntime.SelectTarget(selected.InstanceId);
            }))
        {
            game.ShowNotice("무기 선택을 저장하지 못했습니다.");
            return;
        }
        game.selectWeaponIndex.Value = index;
    }

    public override IObservable<Unit> ObserveChanged() => ObserveAnyChange(Source);

    public override bool Reorder(int origin, int target)
    {
        var weapons = Source;
        if (GameManager.Instance.currentData.pendingEnhancement != null) return false;
        if (origin < 0 || origin >= weapons.Count) return false;
        if (target < 0 || target >= weapons.Count) return false;
        if (origin == target) return false;
        if ((origin == 0 || target == 0) && GameManager.Instance.currentData.soulWeapon?.weaponId != null) return false;

        // 원본 컬렉션 스왑 (ReactiveCollection → ObserveReplace 2회 발생)
        (weapons[origin], weapons[target]) = (weapons[target], weapons[origin]);

        // CurrentItems도 동기화해 다음 Refresh 전까지 일관성 유지
        if (origin < CurrentItems.Count && target < CurrentItems.Count)
            (CurrentItems[origin], CurrentItems[target]) = (CurrentItems[target], CurrentItems[origin]);

        // 선택된 무기 인덱스 따라가기
        int sel = GameManager.Instance.selectWeaponIndex.Value;
        if (origin == sel) GameManager.Instance.selectWeaponIndex.Value = target;
        else if (target == sel) GameManager.Instance.selectWeaponIndex.Value = origin;

        return true;
    }
}

public class MaterialInventoryModel : InventoryModel
{
    private const int SlotCount = 20;

    public override EInvenCategory Category => EInvenCategory.Item;
    public override bool PreserveAspect => true;
    public override bool CanReorder => false;

    private List<MaterialItem> Source => GameManager.Instance.currentData.materials;
    private readonly List<int> sourceIndices = new();
    private const int StackLimit = 999;
    private readonly List<int> quantities = new();

    public override void RefreshItems()
    {
        CurrentItems.Clear();
        sourceIndices.Clear();
        quantities.Clear();
        var stacks = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Source.Count; i++)
        {
            var item = Source[i];
            string id = item.AddressID;
            if (!string.IsNullOrEmpty(id))
            {
                if (stacks.TryGetValue(id, out int slot) && quantities[slot] < StackLimit)
                {
                    quantities[slot]++;
                    continue;
                }
                stacks[id] = CurrentItems.Count;
            }
            CurrentItems.Add(item);
            sourceIndices.Add(i);
            quantities.Add(1);
        }
    }

    internal int StackQuantity(int index) => quantities[index];

    internal static bool CanReceiveBox(IEnumerable<MaterialItem> materials, string boxId)
    {
        int slots = 0;
        foreach (var group in materials.GroupBy(item => item.AddressID))
        {
            int count = group.Count();
            if (group.Key == boxId && count % StackLimit != 0) return true;
            slots += string.IsNullOrEmpty(group.Key) ? count : (count + StackLimit - 1) / StackLimit;
        }
        return slots < SlotCount;
    }

    public override void OnSlotSelected(int index)
    {
        int sourceIndex = sourceIndices[index];
        if (sourceIndex >= Source.Count || Source[sourceIndex] != CurrentItems[index]) return;
        MaterialItem item = Source[sourceIndex];
        if (item.WeaponBox == null && item.action?.IsValid(item) == true)
        {
            item.action.Execute(item);
            Source.RemoveAt(sourceIndex);
        }
    }

    // materials가 일반 List라 가정 → 변경 알림 없음(닫을 때 전체 dirty로 커버됨).
    // 만약 materials도 ReactiveCollection<MaterialItem>이면 아래로 교체:
    //   private ReactiveCollection<MaterialItem> Source => GameManager.Instance.currentData.materials;
    //   public override IObservable<Unit> ObserveChanged() => ObserveAnyChange(Source);
    public override IObservable<Unit> ObserveChanged() => Observable.Empty<Unit>();
}
