using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;

namespace FarmGuardMod.Modules;

public sealed class MineStatusSnapshot
{
    public bool InMine { get; set; }
    public int MineLevel { get; set; }
    public int NearbyMonsters { get; set; }
    public int NearbyOreNodes { get; set; }
    public int PlayerHealth { get; set; }
    public int PlayerMaxHealth { get; set; }
    public string? BestFoodInBag { get; set; }
}

public static class MineEscortModule
{
    // Stardew 1.6 ore, gem, geode, and mineral node ItemIds -> (dropItemId, minCount, maxCount)
    private static readonly Dictionary<string, (string dropId, int min, int max)> OreNodeDrops = new()
    {
        ["751"] = ("(O)378", 1, 3), // Copper node
        ["849"] = ("(O)378", 1, 3),
        ["290"] = ("(O)380", 1, 3), // Iron node
        ["850"] = ("(O)380", 1, 3),
        ["764"] = ("(O)384", 1, 3), // Gold node
        ["765"] = ("(O)386", 1, 3), // Iridium node
        ["46"]  = ("(O)386", 1, 2), // Mystic stone
        ["2"]   = ("(O)72", 1, 1),  // Diamond node
        ["4"]   = ("(O)64", 1, 1),  // Ruby node
        ["6"]   = ("(O)70", 1, 1),  // Jade node
        ["8"]   = ("(O)66", 1, 1),  // Amethyst node
        ["10"]  = ("(O)68", 1, 1),  // Topaz node
        ["12"]  = ("(O)60", 1, 1),  // Emerald node
        ["14"]  = ("(O)62", 1, 1),  // Aquamarine node
        ["44"]  = ("(O)749", 1, 1), // Gem node -> Omni Geode
        ["75"]  = ("(O)535", 1, 1), // Geode
        ["76"]  = ("(O)536", 1, 1), // Frozen Geode
        ["77"]  = ("(O)537", 1, 1), // Magma Geode
        ["95"]  = ("(O)909", 1, 2), // Radioactive node
        ["816"] = ("(O)881", 1, 2), // Bone node
        ["817"] = ("(O)881", 1, 2),
        ["843"] = ("(O)848", 1, 2), // Cinder shard node
        ["844"] = ("(O)848", 1, 2),
    };

    public static MineStatusSnapshot Scan(GameLocation? loc)
    {
        var snap = new MineStatusSnapshot
        {
            PlayerHealth = Game1.player?.health ?? 100,
            PlayerMaxHealth = Game1.player?.maxHealth ?? 100,
            BestFoodInBag = FindBestFoodInPlayerInventory()
        };

        if (loc is not MineShaft mine || Game1.player == null)
            return snap;

        snap.InMine = true;
        snap.MineLevel = mine.mineLevel;
        Point pTile = Game1.player.TilePoint;

        snap.NearbyMonsters = mine.characters
            .OfType<Monster>()
            .Count(m => m.Health > 0 && Vector2.Distance(m.Tile, new Vector2(pTile.X, pTile.Y)) <= 8f);

        snap.NearbyOreNodes = mine.objects.Pairs
            .Count(p => IsValuableOreNode(p.Value) && Vector2.Distance(p.Key, new Vector2(pTile.X, pTile.Y)) <= 9f);

        return snap;
    }

    public static Monster? FindNearestThreat(MineShaft mine, Point center, float maxDist)
    {
        Monster? best = null;
        float bestDist = maxDist;
        Vector2 c = new(center.X, center.Y);
        foreach (Monster m in mine.characters.OfType<Monster>())
        {
            if (m.Health <= 0 || m.isGlider.Value && Vector2.Distance(m.Tile, c) > maxDist)
                continue;
            float d = Vector2.Distance(m.Tile, c);
            if (d < bestDist)
            {
                bestDist = d;
                best = m;
            }
        }
        return best;
    }

    public static Point? FindNearestOreNode(MineShaft mine, Point center, float maxDist)
    {
        Point? best = null;
        float bestDist = maxDist;
        Vector2 c = new(center.X, center.Y);
        foreach (var pair in mine.objects.Pairs)
        {
            if (!IsValuableOreNode(pair.Value))
                continue;
            float d = Vector2.Distance(pair.Key, c);
            if (d < bestDist)
            {
                bestDist = d;
                best = new Point((int)pair.Key.X, (int)pair.Key.Y);
            }
        }
        return best;
    }

    public static bool AttackMonster(MineShaft mine, Monster monster)
    {
        if (monster == null || monster.Health <= 0)
            return false;

        int level = Math.Max(1, mine.mineLevel);
        int minDmg = Math.Min(65, 16 + level / 3);
        int maxDmg = Math.Min(95, 26 + level / 2);

        mine.damageMonster(
            areaOfEffect: monster.GetBoundingBox(),
            minDamage: minDmg,
            maxDamage: maxDmg,
            isBomb: false,
            knockBackModifier: 1.5f,
            addedPrecision: 0,
            critChance: 0.18f,
            critMultiplier: 2.0f,
            triggerMonsterInvincibleTimer: true,
            who: Game1.player);

        mine.playSound("swordswipe", monster.Tile);
        mine.playSound("waterSlosh", monster.Tile);

        // Blue-whale water-wave slash VFX burst around the target monster!
        Vector2 mPos = monster.Position;
        mine.temporarySprites.Add(new TemporaryAnimatedSprite(
            28,
            new Vector2(mPos.X - 16f, mPos.Y - 16f),
            Color.DeepSkyBlue,
            8,
            false,
            50f));
        mine.temporarySprites.Add(new TemporaryAnimatedSprite(
            13,
            new Vector2(mPos.X + 12f, mPos.Y - 8f),
            Color.LightCyan,
            8,
            true,
            55f));
        return true;
    }

    public static bool MineOreNode(MineShaft mine, Point tile, Action<Item> addToBag)
    {
        Vector2 key = new(tile.X, tile.Y);
        if (!mine.objects.TryGetValue(key, out StardewValley.Object obj) || !IsValuableOreNode(obj))
            return false;

        string id = obj.ItemId ?? "";
        mine.objects.Remove(key);
        mine.playSound("hammer", key);

        if (OreNodeDrops.TryGetValue(id, out var drop))
        {
            int count = Game1.random.Next(drop.min, drop.max + 1);
            Item loot = ItemRegistry.Create(drop.dropId, count);
            addToBag(loot);
        }
        else
        {
            addToBag(ItemRegistry.Create("(O)390", 1)); // Stone fallback
        }

        // Small bonus coal chance
        if (Game1.random.NextDouble() < 0.15)
            addToBag(ItemRegistry.Create("(O)382", 1));

        mine.temporarySprites.Add(new TemporaryAnimatedSprite(
            12,
            new Vector2(tile.X * 64f, tile.Y * 64f),
            Color.LightGray,
            8,
            false,
            50f));
        return true;
    }

    public static string? BuildLowVitalsWarning()
    {
        Farmer p = Game1.player;
        if (p == null)
            return null;

        bool lowHp = p.maxHealth > 0 && p.health < p.maxHealth * 0.35f;
        bool lowEnergy = p.MaxStamina > 0 && p.Stamina < p.MaxStamina * 0.25f;
        if (!lowHp && !lowEnergy)
            return null;

        string? bestFood = FindBestFoodInPlayerInventory();
        string foodTip = !string.IsNullOrEmpty(bestFood)
            ? $"快吃背包里的「{bestFood}」！"
            : "背包里没带回血食物，注意撤退安全！";

        if (lowHp)
            return $"危险！你的血量只剩 {p.health}/{p.maxHealth} 啦，{foodTip}";
        return $"体力只剩 {(int)p.Stamina}/{(int)p.MaxStamina} 啦，{foodTip}";
    }

    public static string? FindBestFoodInPlayerInventory()
    {
        if (Game1.player == null)
            return null;

        string? bestName = null;
        int bestScore = 0;
        foreach (Item? item in Game1.player.Items)
        {
            if (item is StardewValley.Object obj && obj.Edibility > 0)
            {
                int score = obj.healthRecoveredOnConsumption() + obj.staminaRecoveredOnConsumption();
                if (score > bestScore)
                {
                    bestScore = score;
                    bestName = string.IsNullOrWhiteSpace(obj.DisplayName) ? obj.Name : obj.DisplayName;
                }
            }
        }
        return bestName;
    }

    private static bool IsValuableOreNode(StardewValley.Object obj)
    {
        if (obj == null || obj.bigCraftable.Value)
            return false;
        return OreNodeDrops.ContainsKey(obj.ItemId ?? "");
    }
}
