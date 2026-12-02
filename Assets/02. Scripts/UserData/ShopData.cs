using System;

[Serializable]
public class ShopSaveData
{
    internal const int MaxAnvilLevel = 5;
    internal const int MaxHammerLevel = 4;

    public int anvilLevel;
    public int hammerLevel;
    public long lastAdsGoldTime;
    public bool visitedShop;
    public int lastDailyBoxCycle;
    public long lastDailyBoxUtcTicks;

    public ShopSaveData()
    {
        anvilLevel = 1;
        hammerLevel = 1;
    }
}
