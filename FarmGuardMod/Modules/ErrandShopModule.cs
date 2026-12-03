using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace FarmGuardMod.Modules;

public sealed record SeedCatalogEntry(string ItemId, string InternalName, string DisplayName, int Price, string Season);

public static class ErrandShopModule
{
    private static readonly (string id, string name, int price, string season)[] RawCatalog =
    {
        // Spring
        ("472", "Parsnip Seeds", 20, "spring"),
        ("473", "Bean Starter", 60, "spring"),
        ("474", "Cauliflower Seeds", 80, "spring"),
        ("475", "Potato Seeds", 50, "spring"),
        ("477", "Kale Seeds", 70, "spring"),
        ("427", "Tulip Bulb", 20, "spring"),
        ("429", "Jazz Seeds", 30, "spring"),
        ("476", "Garlic Seeds", 40, "spring"),
        ("273", "Rice Shoot", 40, "spring"),
        // Summer
        ("479", "Melon Seeds", 80, "summer"),
        ("480", "Tomato Seeds", 50, "summer"),
        ("481", "Blueberry Seeds", 80, "summer"),
        ("482", "Pepper Seeds", 40, "summer"),
        ("483", "Wheat Seeds", 10, "summer"),
        ("484", "Radish Seeds", 40, "summer"),
        ("453", "Poppy Seeds", 100, "summer"),
        ("455", "Spangle Seeds", 50, "summer"),
        ("302", "Hops Starter", 60, "summer"),
        ("487", "Corn Seeds", 150, "summer"),
        ("431", "Sunflower Seeds", 200, "summer"),
        ("485", "Red Cabbage Seeds", 100, "summer"),
        // Fall
        ("488", "Eggplant Seeds", 20, "fall"),
        ("487", "Corn Seeds", 150, "fall"),
        ("490", "Pumpkin Seeds", 100, "fall"),
        ("491", "Bok Choy Seeds", 50, "fall"),
        ("492", "Yam Seeds", 60, "fall"),
        ("493", "Cranberry Seeds", 240, "fall"),
        ("431", "Sunflower Seeds", 200, "fall"),
        ("425", "Fairy Seeds", 200, "fall"),
        ("299", "Amaranth Seeds", 70, "fall"),
        ("301", "Grape Starter", 60, "fall"),
        ("489", "Artichoke Seeds", 30, "fall"),
        ("483", "Wheat Seeds", 10, "fall"),
        // Year-round farm supplies
        ("297", "Grass Starter", 100, "all"),
        ("368", "Basic Fertilizer", 100, "all"),
        ("369", "Quality Fertilizer", 150, "all"),
        ("465", "Speed-Gro", 100, "all"),
    };

    public static List<SeedCatalogEntry> GetCurrentSeasonCatalog()
    {
        string season = (Game1.currentSeason ?? "spring").ToLowerInvariant();
        var list = new List<SeedCatalogEntry>();
        var seen = new HashSet<string>();

        foreach (var (id, internalName, price, s) in RawCatalog)
        {
            if (s != "all" && s != season)
                continue;
            if (!seen.Add(id))
                continue;
            string disp = ItemRegistry.GetData(id)?.DisplayName ?? internalName;
            list.Add(new SeedCatalogEntry(id, internalName, disp, price, s));
        }
        return list;
    }

    public static (bool ok, string message) TryBuySeeds(
        string query,
        int qty,
        Action<Item> addToBag)
    {
        if (qty <= 0 || qty > 200)
            return (false, "单次跑腿购买数量需要在 1 到 200 之间哦。");

        if (!MorningBriefModule.IsPierreOpenNow(out string closedReason))
            return (false, closedReason);

        var catalog = GetCurrentSeasonCatalog();
        string q = (query ?? "").Trim();
        SeedCatalogEntry? match = catalog.FirstOrDefault(e =>
            e.ItemId.Equals(q, StringComparison.OrdinalIgnoreCase) ||
            e.DisplayName.Equals(q, StringComparison.OrdinalIgnoreCase) ||
            e.InternalName.Equals(q, StringComparison.OrdinalIgnoreCase))
            ?? catalog.FirstOrDefault(e =>
                e.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                q.Contains(e.DisplayName.Replace("种子", "").Trim(), StringComparison.OrdinalIgnoreCase) ||
                e.InternalName.Contains(q, StringComparison.OrdinalIgnoreCase));

        if (match == null)
            return (false, $"皮埃尔杂货店当前季节不卖「{q}」哦。");

        int totalCost = match.Price * qty;
        if (Game1.player.Money < totalCost)
            return (false, $"金币不够啦！买 {qty} 个{match.DisplayName}需要 {totalCost}g，目前只有 {Game1.player.Money}g。");

        Game1.player.Money -= totalCost;
        Item bought = ItemRegistry.Create($"(O){match.ItemId}", qty);
        bool wentToPlayer = Game1.player.addItemToInventoryBool(bought, makeActiveObject: false);
        if (!wentToPlayer)
            addToBag(bought);

        Game1.playSound("purchase");
        string where = wentToPlayer ? "放进你背包" : "装进我包里(稍后帮你存箱)";
        return (true, $"跑腿回来啦！花了 {totalCost}g 买了 {qty} 个{match.DisplayName}，已经{where}了！");
    }
}
