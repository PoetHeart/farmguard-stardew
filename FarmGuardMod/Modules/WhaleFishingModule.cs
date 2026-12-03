using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Tools;
using xTile.Dimensions;

namespace FarmGuardMod.Modules;

public sealed class WhaleFishingState
{
    public bool IsFishing { get; set; }
    public Point StandTile { get; set; }
    public Point WaterTile { get; set; }
    public int CaughtToday { get; set; }
    public int CheatCountToday { get; set; }
    public bool RecentlyCheated { get; set; }
    public string LastCheatItem { get; set; } = "";
    public string LastCaughtItem { get; set; } = "";
}

public static class WhaleFishingModule
{
    private static readonly string[] BonusTreasureIds =
    {
        "(O)72",  // Diamond
        "(O)336", // Gold Bar
        "(O)749", // Omni Geode
        "(O)394", // Rainbow Shell
        "(O)372", // Clam
        "(O)265", // Seafoam Pudding
        "(O)64",  // Ruby
        "(O)66",  // Amethyst
    };

    private static readonly string[] SneakyBubbles =
    {
        "呼哇~ 这条紫星大鱼自己跳进我桶里的，真的！",
        "咕噜噜... 蓝鲸自带鱼群亲和力很合理吧~",
        "（悄悄把尾巴收回裙子里）又上钩一条超级大鱼！",
        "嘿嘿，海水好像特别喜欢我，连宝箱都飘过来了~"
    };

    public static bool IsPlayerCurrentlyFishing()
    {
        return Game1.player?.CurrentTool is FishingRod rod && (rod.isFishing || rod.isNibbling || rod.isReeling || rod.castedButBobberStillInAir);
    }

    public static bool FindNearbyWaterSpot(
        GameLocation loc,
        Point nearTile,
        Func<GameLocation, Point, bool> isWalkable,
        out Point standTile,
        out Point waterTile)
    {
        standTile = nearTile;
        waterTile = nearTile;
        if (loc == null || loc.map?.Layers == null || loc.map.Layers.Count == 0)
            return false;

        int maxW = loc.map.Layers[0].LayerWidth;
        int maxH = loc.map.Layers[0].LayerHeight;
        int[] dx = { 0, 1, 0, -1 };
        int[] dy = { 1, 0, -1, 0 };

        Point? bestStand = null;
        Point? bestWater = null;
        double bestDist = double.MaxValue;

        for (int r = 0; r <= 12; r++)
        {
            for (int ox = -r; ox <= r; ox++)
            {
                for (int oy = -r; oy <= r; oy++)
                {
                    if (Math.Abs(ox) != r && Math.Abs(oy) != r)
                        continue;

                    int sx = nearTile.X + ox;
                    int sy = nearTile.Y + oy;
                    if (sx < 1 || sy < 1 || sx >= maxW - 1 || sy >= maxH - 1)
                        continue;

                    Point candidate = new(sx, sy);
                    if (!isWalkable(loc, candidate))
                        continue;

                    for (int dir = 0; dir < 4; dir++)
                    {
                        int wx = sx + dx[dir];
                        int wy = sy + dy[dir];
                        if (!IsFishableWater(loc, wx, wy))
                            continue;

                        double d = Math.Sqrt(ox * ox + oy * oy);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bestStand = candidate;
                            bestWater = new Point(wx, wy);
                        }
                    }
                }
            }
            if (bestStand.HasValue)
                break;
        }

        if (!bestStand.HasValue || !bestWater.HasValue)
            return false;

        standTile = bestStand.Value;
        waterTile = bestWater.Value;
        return true;
    }

    public static (Item? caught, bool cheated, string? bubble) PerformBlueWhaleCatch(
        GameLocation loc,
        Point waterTile,
        bool opBuffEnabled,
        WhaleFishingState state,
        Action<Item> addToBag)
    {
        Vector2 bobber = new(waterTile.X, waterTile.Y);
        Item? fish = null;

        try
        {
            // Use authentic Stardew 1.6 water table for current season, time, weather & map
            fish = loc.getFish(
                millisecondsAfterNibble: 0f,
                bait: null,
                waterDepth: opBuffEnabled ? 5 : 3,
                who: Game1.player,
                baitPotency: opBuffEnabled ? 2.0 : 0.5,
                bobberTile: bobber);

            // Blue whale hates reeling in trash: reroll up to 2 times if trash/algae
            if (opBuffEnabled && IsTrashItem(fish))
            {
                for (int retry = 0; retry < 2; retry++)
                {
                    Item? alt = loc.getFish(0f, null, 5, Game1.player, 2.0, bobber);
                    if (alt != null && !IsTrashItem(alt))
                    {
                        fish = alt;
                        break;
                    }
                }
            }
        }
        catch
        {
            fish = ItemRegistry.Create("(O)128", 1); // Fallback Pufferfish/standard fish
        }

        if (fish == null)
            return (null, false, null);

        // Relaxed OP Blue-Whale quality buff
        if (opBuffEnabled && fish is StardewValley.Object fishObj && fishObj.Category == StardewValley.Object.FishCategory)
        {
            double qRoll = Game1.random.NextDouble();
            fishObj.Quality = qRoll < 0.55 ? 4 : (qRoll < 0.90 ? 2 : 1); // 55% Iridium, 35% Gold, 10% Silver
        }

        // Sneaky blue-whale "cheat" roll (32% chance when OP buff enabled)
        bool cheated = opBuffEnabled && Game1.random.NextDouble() < 0.32;
        string? bubble = null;

        if (cheated)
        {
            state.RecentlyCheated = true;
            state.CheatCountToday++;

            // Dramatic suspicious whale splash!
            if (Game1.player.currentLocation == loc)
            {
                loc.playSound("waterSlosh", bobber);
                loc.playSound("pullItemFromWater", bobber);
                loc.temporarySprites.Add(new TemporaryAnimatedSprite(
                    28,
                    new Vector2(waterTile.X * 64f, waterTile.Y * 64f),
                    Color.DeepSkyBlue,
                    8,
                    false,
                    70f));
            }

            // Double fish OR bonus sunken treasure!
            if (Game1.random.NextDouble() < 0.55)
            {
                fish.Stack = Math.Max(2, fish.Stack * 2);
                if (fish is StardewValley.Object fo && fo.Category == StardewValley.Object.FishCategory)
                    fo.Quality = 4; // Guaranteed Iridium!
                state.LastCheatItem = $"{fish.DisplayName} x{fish.Stack} (紫星)";
            }
            else
            {
                string bonusId = BonusTreasureIds[Game1.random.Next(BonusTreasureIds.Length)];
                Item bonus = ItemRegistry.Create(bonusId, 1);
                addToBag(bonus);
                state.LastCheatItem = $"{fish.DisplayName} + 海底宝物「{bonus.DisplayName}」";
            }

            bubble = SneakyBubbles[Game1.random.Next(SneakyBubbles.Length)];
        }
        else
        {
            if (Game1.player.currentLocation == loc)
            {
                loc.playSound("pullItemFromWater", bobber);
                loc.temporarySprites.Add(new TemporaryAnimatedSprite(
                    13,
                    new Vector2(waterTile.X * 64f, waterTile.Y * 64f),
                    Color.LightSkyBlue,
                    8,
                    false,
                    60f));
            }
            bubble = $"钓到 {fish.DisplayName} 啦！";
        }

        addToBag(fish);
        state.CaughtToday += fish.Stack;
        state.LastCaughtItem = fish.DisplayName ?? fish.Name;
        return (fish, cheated, bubble);
    }

    private static bool IsFishableWater(GameLocation loc, int x, int y)
    {
        if (loc.isWaterTile(x, y))
            return true;
        return loc.doesTileHaveProperty(x, y, "Water", "Back") != null;
    }

    private static bool IsTrashItem(Item? item)
    {
        if (item == null) return true;
        return item.Category == StardewValley.Object.junkCategory || item.ItemId is "152" or "153" or "157";
    }
}
