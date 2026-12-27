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
    internal bool Equipment, Daily;
    internal int Cost => Daily ? Expedition.GuildState.DailyCost : Expedition.GuildState.BoxCost;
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
        internal readonly int Part;
        internal readonly ERarity Rarity;
        internal string Name => Weapon?.WeaponName ?? $"{Rarity} {Expedition.GuildState.Slots[Part]}";

        internal Card(int slot, int rank, bool isNew)
        {
            Weapon = null;
            Part = slot;
            Rarity = (ERarity)(rank - 1);
            IsNew = isNew;
        }

        internal Card(Weapon weapon, bool isNew)
        {
            Weapon = weapon;
            Part = -1;
            Rarity = weapon.Rarity;
            IsNew = isNew;
        }
    }

    private readonly List<Action> presentations;
    internal IReadOnlyList<Card> Cards { get; }
    internal ERarity HighestRarity { get; }

    internal WeaponBoxResult(Card[] cards, List<Action> presentations)
    {
        Cards = Array.AsReadOnly(cards);
        HighestRarity = cards.Max(card => card.Rarity);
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
        if (request.Equipment)
        {
            int limit = request.Daily ? (request.Slot.guild.daily >= Expedition.GuildState.Day ? 0 : 1) : 30;
            int affordable = (int)Math.Min(limit, Math.Max(0,game.gold.Value) / request.Cost);
            return (affordable, limit, affordable);
        }
        int owned = request.Slot.materials.Count(item => item.AddressID == request.Box.AddressID);
        int empty = Math.Max(0, WeaponInventoryModel.SlotCount - request.Slot.myWeapons.Count);
        return (owned, empty, Math.Min(owned, empty));
    }

    private bool OpenEquipment(WeaponBoxOpenRequest request,int quantity,out WeaponBoxResult result,out string error)
    {
        result = null;
        error = "구매 가능 수량을 다시 확인하세요.";
        if (quantity < 1 || quantity > Counts(request).Maximum) return false;
        var previous = request.Slot.guild;
        var next = previous.Copy();
        var cards = new WeaponBoxResult.Card[quantity];
        var notifications = new List<Action>();
        opening = true;
        try
        {
            for (int i=0; i<quantity; i++)
            {
                int part = (int)(nextRoll()*4);
                int rank = next.Draw(request.Daily, part, (int)(nextRoll()*10000));
                cards[i] = new WeaponBoxResult.Card(part,rank,next.Count(part,rank)==1);
            }
            request.Committed = game.traitService.TrySaveWithDeferredPresentation(() =>
            {
                request.Slot.guild = next;
                game.gold.Value -= (long)quantity * request.Cost;
            },notifications);
            if (!request.Committed) { error = "저장 실패 · 다시 시도하세요."; return false; }
            result = new WeaponBoxResult(cards,notifications);
            error = null;
            return true;
        }
        finally
        {
            if (!request.Committed) request.Slot.guild = previous;
            opening = false;
        }
    }

    internal bool TryOpen(WeaponBoxOpenRequest request, int quantity, out WeaponBoxResult result, out string error)
    {
        result = null;
        error = "현재 상자를 열 수 없습니다.";
        if (opening || request == null) return false;
        if (request.Equipment) return OpenEquipment(request,quantity,out result,out error);
        if (request.Box?.WeaponBox == null ||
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
