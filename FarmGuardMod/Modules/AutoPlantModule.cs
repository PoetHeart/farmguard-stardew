using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using xTile.Dimensions;

namespace FarmGuardMod.Modules;

public sealed class AvailableSeedInfo
{
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Count { get; set; }
}

public static class AutoPlantModule
{
    private static readonly string[] FertilizerPriorityIds =
    {
        "919", // Deluxe Fertilizer
        "369", // Quality Fertilizer
        "466", // Deluxe Speed-Gro
        "465", // Speed-Gro
        "368", // Basic Fertilizer
    };

    public static List<AvailableSeedInfo> ScanAvailableSeeds(Farm farm, IReadOnlyList<Item> companionBag)
    {
        var map = new Dictionary<string, AvailableSeedInfo>(StringComparer.OrdinalIgnoreCase);

        void CollectFrom(IEnumerable<Item?> items)
        {
            foreach (Item? item in items)
            {
                if (item == null || item.Stack <= 0 || item.Category != StardewValley.Object.SeedsCategory)
                    continue;
                string id = item.ItemId ?? "";
                if (string.IsNullOrEmpty(id))
                    continue;
                if (!map.TryGetValue(id, out AvailableSeedInfo? info))
                {
                    info = new AvailableSeedInfo
                    {
                        ItemId = id,
                        Name = item.Name ?? id,
                        DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? (item.Name ?? id) : item.DisplayName,
                        Count = 0
                    };
                    map[id] = info;
                }
                info.Count += item.Stack;
            }
        }

        CollectFrom(companionBag);
        if (farm != null)
        {
            foreach (var obj in farm.objects.Values)
            {
                if (obj is Chest chest && chest.playerChest.Value)
                    CollectFrom(chest.Items);
            }
        }
        if (Game1.player != null)
            CollectFrom(Game1.player.Items);

        return map.Values.OrderByDescending(s => s.Count).ToList();
    }

    public static List<Point> FindPlantableTiles(Farm farm, Point anchor, string? areaHint, int maxCount)
    {
        // Determine center bias based on player's natural-language area hint
        Point center = anchor;
        string hint = (areaHint ?? "").Trim().ToLowerInvariant();
        if (hint is "south" or "南" or "南边" or "下面")
            center = new Point(anchor.X, anchor.Y + 6);
        else if (hint is "north" or "北" or "北边" or "上面")
            center = new Point(anchor.X, Math.Max(4, anchor.Y - 6));
        else if (hint is "west" or "西" or "西边" or "左边")
            center = new Point(Math.Max(4, anchor.X - 6), anchor.Y);
        else if (hint is "east" or "东" or "东边" or "右边")
            center = new Point(anchor.X + 6, anchor.Y);

        var candidates = new List<(double score, Point pt)>();
        int mapW = farm.map.Layers[0].LayerWidth;
        int mapH = farm.map.Layers[0].LayerHeight;

        for (int dx = -12; dx <= 12; dx++)
        {
            for (int dy = -12; dy <= 12; dy++)
            {
                int x = center.X + dx;
                int y = center.Y + dy;
                if (x < 3 || y < 3 || x >= mapW - 3 || y >= mapH - 3)
                    continue;
                Point pt = new(x, y);
                if (!IsTilePlantable(farm, pt))
                    continue;

                // Prefer already-tilled empty HoeDirt first, then tidy clusters near center
                bool alreadyTilled = farm.terrainFeatures.TryGetValue(new Vector2(x, y), out TerrainFeature tf) && tf is HoeDirt;
                double d = Math.Sqrt(dx * dx + dy * dy);
                double score = d - (alreadyTilled ? 6.0 : 0.0);
                candidates.Add((score, pt));
            }
        }

        return candidates
            .OrderBy(c => c.score)
            .Take(Math.Max(1, Math.Min(60, maxCount)))
            .Select(c => c.pt)
            .ToList();
    }

    public static bool TryTillFertilizePlantAndWater(
        Farm farm,
        Point tile,
        string seedItemId,
        List<Item> companionBag,
        bool useFertilizer,
        out bool usedFert)
    {
        usedFert = false;
        Vector2 key = new(tile.X, tile.Y);

        if (!IsTilePlantable(farm, tile))
            return false;

        // 1. Ensure seed exists & verify it can grow in current season BEFORE consuming
        if (!HasItemIdAvailable(farm, companionBag, seedItemId))
            return false;

        // 2. Till the soil if needed
        HoeDirt dirt;
        if (farm.terrainFeatures.TryGetValue(key, out TerrainFeature existingTf) && existingTf is HoeDirt existingDirt)
        {
            dirt = existingDirt;
        }
        else
        {
            dirt = new HoeDirt();
            farm.terrainFeatures.Add(key, dirt);
            if (Game1.player?.currentLocation == farm)
                farm.playSound("hoeHit", key);
        }

        // 3. Apply fertilizer if available & soil doesn't already have one
        if (useFertilizer && string.IsNullOrEmpty(dirt.fertilizer.Value))
        {
            foreach (string fertId in FertilizerPriorityIds)
            {
                if (HasItemIdAvailable(farm, companionBag, fertId) && dirt.CanApplyFertilizer($"(O){fertId}"))
                {
                    if (ConsumeOneItemById(farm, companionBag, fertId))
                    {
                        dirt.plant($"(O){fertId}", Game1.player, isFertilizer: true);
                        usedFert = true;
                        break;
                    }
                }
            }
        }

        // 4. Plant the seed via Stardew 1.6 official HoeDirt.plant
        if (!dirt.canPlantThisSeedHere(seedItemId, isFertilizer: false))
            return false;

        if (!ConsumeOneItemById(farm, companionBag, seedItemId))
            return false;

        bool planted = dirt.plant(seedItemId, Game1.player, isFertilizer: false);
        if (!planted)
        {
            // Refund seed cleanly if plant rejected
            companionBag.Add(ItemRegistry.Create($"(O){seedItemId}", 1));
            return false;
        }

        // 5. Immediately water the newly planted crop!
        dirt.state.Value = HoeDirt.watered;
        if (Game1.player?.currentLocation == farm)
        {
            farm.playSound("dirtyHit", key);
            farm.playSound("slosh", key);
            farm.temporarySprites.Add(new TemporaryAnimatedSprite(
                13, new Vector2(tile.X * 64f, tile.Y * 64f), Color.LightSkyBlue, 8, false, 55f));
        }

        return true;
    }

    public static string? ResolveSeedId(Farm farm, IReadOnlyList<Item> companionBag, string query)
    {
        var seeds = ScanAvailableSeeds(farm, companionBag);
        if (seeds.Count == 0)
            return null;

        string q = (query ?? "").Trim();
        if (string.IsNullOrEmpty(q) || q.Equals("any", StringComparison.OrdinalIgnoreCase))
            return seeds[0].ItemId;

        AvailableSeedInfo? exact = seeds.FirstOrDefault(s =>
            s.ItemId.Equals(q, StringComparison.OrdinalIgnoreCase) ||
            s.DisplayName.Equals(q, StringComparison.OrdinalIgnoreCase) ||
            s.Name.Equals(q, StringComparison.OrdinalIgnoreCase));
        if (exact != null)
            return exact.ItemId;

        AvailableSeedInfo? fuzzy = seeds.FirstOrDefault(s =>
            s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            q.Contains(s.DisplayName.Replace("种子", "").Trim(), StringComparison.OrdinalIgnoreCase) ||
            s.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
        return fuzzy?.ItemId;
    }

    private static bool IsTilePlantable(Farm farm, Point tile)
    {
        Vector2 v = new(tile.X, tile.Y);
        if (farm.objects.ContainsKey(v) || farm.getBuildingAt(v) != null || farm.isWaterTile(tile.X, tile.Y))
            return false;
        foreach (ResourceClump clump in farm.resourceClumps)
        {
            if (clump.occupiesTile(tile.X, tile.Y))
                return false;
        }
        if (farm.terrainFeatures.TryGetValue(v, out TerrainFeature tf))
        {
            return tf is HoeDirt dirt && dirt.crop == null;
        }
        if (farm.doesTileHaveProperty(tile.X, tile.Y, "Diggable", "Back") == null)
            return false;
        if (!farm.isTilePassable(new Location(tile.X, tile.Y), Game1.viewport))
            return false;
        return farm.CanItemBePlacedHere(v);
    }

    private static bool HasItemIdAvailable(Farm farm, List<Item> bag, string itemId)
    {
        if (bag.Any(i => i != null && i.ItemId == itemId && i.Stack > 0))
            return true;
        foreach (var obj in farm.objects.Values)
        {
            if (obj is Chest chest && chest.playerChest.Value &&
                chest.Items.Any(i => i != null && i.ItemId == itemId && i.Stack > 0))
                return true;
        }
        if (Game1.player != null && Game1.player.Items.Any(i => i != null && i.ItemId == itemId && i.Stack > 0))
            return true;
        return false;
    }

    private static bool ConsumeOneItemById(Farm farm, List<Item> bag, string itemId)
    {
        for (int i = bag.Count - 1; i >= 0; i--)
        {
            Item it = bag[i];
            if (it != null && it.ItemId == itemId && it.Stack > 0)
            {
                it.Stack--;
                if (it.Stack <= 0) bag.RemoveAt(i);
                return true;
            }
        }
        foreach (var obj in farm.objects.Values)
        {
            if (obj is not Chest chest || !chest.playerChest.Value) continue;
            for (int i = 0; i < chest.Items.Count; i++)
            {
                Item? it = chest.Items[i];
                if (it != null && it.ItemId == itemId && it.Stack > 0)
                {
                    it.Stack--;
                    if (it.Stack <= 0) chest.Items[i] = null;
                    return true;
                }
            }
        }
        if (Game1.player != null)
        {
            for (int i = 0; i < Game1.player.Items.Count; i++)
            {
                Item? it = Game1.player.Items[i];
                if (it != null && it.ItemId == itemId && it.Stack > 0)
                {
                    it.Stack--;
                    if (it.Stack <= 0) Game1.player.Items[i] = null;
                    return true;
                }
            }
        }
        return false;
    }
}
