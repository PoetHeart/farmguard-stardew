using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace FarmGuardMod.Modules;

public sealed class ForageTarget
{
    public Point Tile { get; set; }
    public string Kind { get; set; } = ""; // "forage" | "bush" | "trash"
    public string? TrashCanId { get; set; }
}

public static class ExplorationModule
{
    private static readonly HashSet<string> CheckedTrashToday = new(StringComparer.OrdinalIgnoreCase);

    private static readonly (string id, double weight)[] TrashLootTable =
    {
        ("(O)382", 0.20), // Coal
        ("(O)216", 0.16), // Bread
        ("(O)206", 0.12), // Field Snack
        ("(O)223", 0.12), // Cookie
        ("(O)80", 0.12),  // Quartz
        ("(O)378", 0.12), // Copper Ore
        ("(O)388", 0.10), // Wood
        ("(O)168", 0.06), // Trash
    };

    public static void ResetDaily()
    {
        CheckedTrashToday.Clear();
    }

    public static bool IsOutdoorExplorationMap(GameLocation? loc)
    {
        if (loc == null || !loc.IsOutdoors)
            return false;
        return loc is not Farm;
    }

    public static List<ForageTarget> ScanForageTargets(GameLocation loc, bool includeTrashCans)
    {
        var results = new List<ForageTarget>();
        if (loc == null || loc is Farm)
            return results;

        // 1. Ground forageables & beach shells
        foreach (var pair in loc.objects.Pairs)
        {
            StardewValley.Object obj = pair.Value;
            if (obj != null && obj.IsSpawnedObject && !obj.bigCraftable.Value)
            {
                results.Add(new ForageTarget
                {
                    Tile = new Point((int)pair.Key.X, (int)pair.Key.Y),
                    Kind = "forage"
                });
            }
        }

        // 2. Salmonberry / Blackberry bushes in bloom
        foreach (LargeTerrainFeature ltf in loc.largeTerrainFeatures)
        {
            if (ltf is Bush bush && bush.tileSheetOffset.Value == 1 && bush.inBloom())
            {
                results.Add(new ForageTarget
                {
                    Tile = new Point((int)bush.Tile.X, (int)bush.Tile.Y),
                    Kind = "bush"
                });
            }
        }

        // 3. Pelican Town trash cans (checked once per day, socially safe)
        if (includeTrashCans && loc.Name == "Town" && loc.map?.Layers != null && loc.map.Layers.Count > 0)
        {
            int w = loc.map.Layers[0].LayerWidth;
            int h = loc.map.Layers[0].LayerHeight;
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    string? action = loc.doesTileHaveProperty(x, y, "Action", "Buildings");
                    if (string.IsNullOrEmpty(action) || !action.StartsWith("Garbage ", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string canId = action.Trim();
                    if (CheckedTrashToday.Contains(canId))
                        continue;
                    results.Add(new ForageTarget
                    {
                        Tile = new Point(x, y),
                        Kind = "trash",
                        TrashCanId = canId
                    });
                }
            }
        }

        return results;
    }

    public static (bool ok, string? note) TryCollectTarget(
        GameLocation loc,
        ForageTarget target,
        Action<Item> addToBag)
    {
        if (loc == null)
            return (false, null);

        if (target.Kind == "forage")
        {
            Vector2 key = new(target.Tile.X, target.Tile.Y);
            if (!loc.objects.TryGetValue(key, out StardewValley.Object obj) || !obj.IsSpawnedObject || obj.bigCraftable.Value)
                return (false, null);

            loc.objects.Remove(key);
            addToBag(obj);
            if (Game1.player.currentLocation == loc)
                loc.playSound("pickUpItem", key);
            return (true, null);
        }

        if (target.Kind == "bush")
        {
            Bush? bush = loc.largeTerrainFeatures
                .OfType<Bush>()
                .FirstOrDefault(b => (int)b.Tile.X == target.Tile.X && (int)b.Tile.Y == target.Tile.Y);
            if (bush == null || bush.tileSheetOffset.Value != 1 || !bush.inBloom())
                return (false, null);

            bush.tileSheetOffset.Value = 0;
            bush.setUpSourceRect();
            string berryId = Game1.currentSeason == "fall" ? "(O)410" : "(O)296";
            addToBag(ItemRegistry.Create(berryId, 2));
            if (Game1.player.currentLocation == loc)
                loc.playSound("leafrustle", bush.Tile);
            return (true, null);
        }

        if (target.Kind == "trash" && !string.IsNullOrEmpty(target.TrashCanId))
        {
            if (CheckedTrashToday.Contains(target.TrashCanId))
                return (false, null);

            // Social safety: check if any villager (except Linus & our companion) is within 7 tiles
            bool witnessNearby = loc.characters.Any(npc =>
                npc != null &&
                npc.IsVillager &&
                npc.Name != "Linus" &&
                npc.Name != "FarmGuardCompanion" &&
                Vector2.Distance(npc.Tile, new Vector2(target.Tile.X, target.Tile.Y)) <= 7.5f);

            if (witnessNearby)
            {
                CheckedTrashToday.Add(target.TrashCanId);
                return (false, "旁边有村民看着呢，先不翻垃圾桶啦~");
            }

            CheckedTrashToday.Add(target.TrashCanId);
            if (Game1.player.currentLocation == loc)
                loc.playSound("trashcan", new Vector2(target.Tile.X, target.Tile.Y));

            if (Game1.random.NextDouble() < 0.55)
            {
                Item loot = RollTrashLoot();
                addToBag(loot);
                return (true, $"嘿嘿，在没人看见的时候翻到了 {loot.DisplayName}！");
            }
            return (true, null);
        }

        return (false, null);
    }

    private static Item RollTrashLoot()
    {
        double r = Game1.random.NextDouble();
        double acc = 0;
        foreach (var (id, weight) in TrashLootTable)
        {
            acc += weight;
            if (r <= acc)
                return ItemRegistry.Create(id, 1);
        }
        return ItemRegistry.Create("(O)216", 1);
    }
}
