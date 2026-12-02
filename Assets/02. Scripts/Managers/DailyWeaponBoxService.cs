using System;

internal enum DailyWeaponBoxState
{
    Unavailable,
    Available,
    Claimed,
    ClockBehind,
    InventoryFull
}

internal sealed class DailyWeaponBoxService
{
    internal const int Quantity = 1;
    private readonly GameManager game;
    private string itemId;
    private UserData observedSlot;
    private long newestUtcTicks;
    private bool claiming;

    internal DailyWeaponBoxService(GameManager game) => this.game = game;

    internal void Configure(string dailyItemId) => itemId = dailyItemId;

    internal MaterialItem Item => itemId == null ? null : game.allOfItemsDictionary[itemId] as MaterialItem;

    internal static int Cycle(DateTimeOffset localNow) =>
        (int)(localNow.Date.Ticks / TimeSpan.TicksPerDay) + (localNow.Hour < 6 ? 0 : 1);

    internal DailyWeaponBoxState GetState(DateTimeOffset localNow)
    {
        var slot = game.currentData;
        if (slot == null || Item == null) return DailyWeaponBoxState.Unavailable;
        var shop = slot.shopData;
        if (observedSlot != slot)
        {
            observedSlot = slot;
            newestUtcTicks = shop.lastDailyBoxUtcTicks;
        }
        long utc = localNow.UtcDateTime.Ticks;
        int cycle = Cycle(localNow);
        if (utc < newestUtcTicks || cycle < shop.lastDailyBoxCycle)
            return DailyWeaponBoxState.ClockBehind;
        newestUtcTicks = utc;
        if (cycle == shop.lastDailyBoxCycle && shop.lastDailyBoxUtcTicks != 0)
            return DailyWeaponBoxState.Claimed;
        if (!MaterialInventoryModel.CanReceiveBox(slot.materials, itemId))
            return DailyWeaponBoxState.InventoryFull;
        return DailyWeaponBoxState.Available;
    }

    internal bool TryClaim(DateTimeOffset localNow)
    {
        if (claiming || GetState(localNow) != DailyWeaponBoxState.Available)
            return false;
        claiming = true;
        try
        {
            var slot = game.currentData;
            return game.traitService.TrySaveAction(() =>
            {
                game.userDataManager.GetItems(itemId, Quantity);
                slot.shopData.lastDailyBoxCycle = Cycle(localNow);
                slot.shopData.lastDailyBoxUtcTicks = localNow.UtcDateTime.Ticks;
            });
        }
        finally { claiming = false; }
    }
}
