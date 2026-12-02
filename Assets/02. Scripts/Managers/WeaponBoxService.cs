using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class WeaponBoxCatalogData
{
    public string DailyItemId { get; set; }
    public List<MaterialItem> Items { get; set; }
    public Dictionary<ERarity, double> DefaultWeights { get; set; }
}

internal sealed class WeaponBoxOpenRequest
{
    internal readonly UserData Slot;
    internal readonly MaterialItem Box;
    internal bool Committed;

    internal WeaponBoxOpenRequest(UserData slot, MaterialItem box)
    {
        Slot = slot;
        Box = box;
    }
}

internal sealed class WeaponBoxResult
{
    internal readonly struct Card
    {
        internal readonly Weapon Weapon;
        internal readonly bool IsNew;

        internal Card(Weapon weapon, bool isNew)
        {
            Weapon = weapon;
            IsNew = isNew;
        }
    }

    private readonly List<Action> presentations;
    internal IReadOnlyList<Card> Cards { get; }
    internal ERarity HighestRarity { get; }

    internal WeaponBoxResult(Card[] cards, List<Action> presentations)
    {
        Cards = Array.AsReadOnly(cards);
        HighestRarity = cards.Max(card => card.Weapon.Rarity);
        this.presentations = presentations;
    }

    internal void PresentAchievements()
    {
        var pending = presentations.ToArray();
        presentations.Clear();
        foreach (var present in pending)
            try { present(); } catch (Exception error) { UnityEngine.Debug.LogException(error); }
    }
}

internal sealed class WeaponBoxService
{
    private readonly GameManager game;
    private readonly Func<double> nextRoll;
    private IReadOnlyDictionary<ERarity, double> weights;
    private bool opening;

    internal WeaponBoxService(GameManager game) : this(game, new Random().NextDouble) { }

    internal WeaponBoxService(GameManager game, Func<double> nextRoll)
    {
        this.game = game;
        this.nextRoll = nextRoll;
    }

    internal void Configure(IReadOnlyDictionary<ERarity, double> defaults) => weights = defaults;

    internal WeaponBoxOpenRequest Prepare(MaterialItem box) => new(game.currentData, box);

    internal (int Owned, int Empty, int Maximum) Counts(WeaponBoxOpenRequest request)
    {
        if (request.Slot == null || request.Slot != game.currentData || request.Committed)
            return default;
        int owned = request.Slot.materials.Count(item => item.AddressID == request.Box.AddressID);
        int empty = Math.Max(0, WeaponInventoryModel.SlotCount - request.Slot.myWeapons.Count);
        return (owned, empty, Math.Min(owned, empty));
    }

    internal bool TryOpen(WeaponBoxOpenRequest request, int quantity, out WeaponBoxResult result, out string error)
    {
        result = null;
        error = "현재 상자를 열 수 없습니다.";
        if (opening || request == null || request.Box?.WeaponBox == null ||
            !ReferenceEquals(game.allOfItemsDictionary[request.Box.AddressID], request.Box) ||
            !game.weaponCodex.Available)
            return false;

        var counts = Counts(request);
        if (quantity < 1 || quantity > counts.Maximum)
        {
            error = counts.Empty == 0 && request.Slot == game.currentData && !request.Committed
                ? "무기 인벤토리에 빈 슬롯이 부족합니다."
                : "사용 수량을 다시 선택해 주세요.";
            return false;
        }

        WeaponBoxPool pool;
        try { pool = new WeaponBoxPool(request.Box.WeaponBox, game.allOfWeaponDictionary.Values, weights); }
        catch (ArgumentException invalid)
        {
            UnityEngine.Debug.LogWarning($"무기 랜덤 박스 {request.Box.AddressID}: {invalid.Message}");
            error = invalid.Message;
            return false;
        }

        opening = true;
        try
        {
            var cards = new WeaponBoxResult.Card[quantity];
            var notifications = new List<Action>();
            if (!game.traitService.TrySaveWithDeferredPresentation(() =>
                {
                    var materials = request.Slot.materials;
                    for (int i = 0, removed = 0; removed < quantity;)
                    {
                        if (materials[i].AddressID != request.Box.AddressID) { i++; continue; }
                        materials.RemoveAt(i);
                        removed++;
                    }
                    for (int i = 0; i < cards.Length; i++)
                    {
                        var definition = pool.Draw(nextRoll(), nextRoll());
                        var weapon = game.userDataManager.AddOwnedWeapon(definition, false, out bool discovered);
                        cards[i] = new WeaponBoxResult.Card(weapon, discovered);
                    }
                    game.achievementManager.CheckAchievement(ConditionType.HasItem, 0);
                }, notifications))
            {
                error = "상자 사용을 저장하지 못했습니다.";
                return false;
            }
            request.Committed = true;
            result = new WeaponBoxResult(cards, notifications);
            error = null;
            return true;
        }
        finally { opening = false; }
    }
}
