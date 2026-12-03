using System;
using Microsoft.Xna.Framework;
using StardewValley;

namespace FarmGuardMod.Modules;

public static class WhaleGiftModule
{
    private static readonly (string id, int minQty, int maxQty)[] CommonGifts =
    {
        ("(O)395", 1, 1), // Coffee
        ("(O)253", 1, 1), // Triple Shot Espresso
        ("(O)196", 1, 1), // Salad
        ("(O)156", 1, 1), // Algae Soup
        ("(O)770", 2, 4), // Mixed Seeds
        ("(O)369", 2, 4), // Quality Fertilizer
        ("(O)465", 2, 3), // Speed-Gro
        ("(O)382", 2, 4), // Coal
        ("(O)378", 3, 5), // Copper Ore
        ("(O)380", 2, 4), // Iron Ore
        ("(O)709", 1, 3), // Hardwood
        ("(O)223", 1, 1), // Cookie
    };

    private static readonly (string id, int minQty, int maxQty)[] OceanGifts =
    {
        ("(O)394", 1, 1), // Rainbow Shell
        ("(O)393", 1, 2), // Coral
        ("(O)397", 1, 1), // Sea Urchin
        ("(O)749", 1, 2), // Omni Geode
        ("(O)265", 1, 1), // Seafoam Pudding
        ("(O)149", 1, 1), // Octopus
        ("(O)155", 1, 1), // Super Cucumber
        ("(O)797", 1, 1), // Pearl
    };

    private static readonly (string id, int minQty, int maxQty)[] RareGifts =
    {
        ("(O)66", 1, 1),          // Amethyst
        ("(O)64", 1, 1),          // Ruby
        ("(O)60", 1, 1),          // Emerald
        ("(O)72", 1, 1),          // Diamond
        ("(O)336", 1, 1),         // Gold Bar
        ("(O)MysteryBox", 1, 1),  // Mystery Box (Stardew 1.6!)
    };

    private static readonly string[] CommonLines =
    {
        "刚才在围裙口袋里翻出「{0}」，扔你脚边啦~",
        "辛苦啦！大肥鱼请你收下这份「{0}」~",
        "锵锵~ 顺手掏出个「{0}」给你用！"
    };

    private static readonly string[] OceanLines =
    {
        "这是我私藏的海边宝贝「{0}」，送给你啦！",
        "蓝鲸口袋里的海洋特产「{0}」，快捡起来~"
    };

    private static readonly string[] RareLines =
    {
        "哇！！看我从鲸鱼尾巴后掏出了什么——「{0}」！快捡起来(・ω<)",
        "超级大惊喜！大肥鱼藏了好久的「{0}」，送给你啦！"
    };

    public static (bool dropped, string? message) TryDropRandomGift(
        NPC npc,
        GameLocation loc,
        ref int giftsDroppedToday,
        int maxDailyGifts)
    {
        if (npc == null || loc == null || Game1.player == null)
            return (false, null);
        if (Game1.player.currentLocation != loc)
            return (false, null);
        if (giftsDroppedToday >= maxDailyGifts)
            return (false, null);

        double roll = Game1.random.NextDouble();
        Item gift;
        string template;

        if (roll < 0.02)
        {
            // 2% ultra-lucky jackpot: Prismatic Shard!
            gift = ItemRegistry.Create("(O)74", 1);
            template = "天呐！！大肥鱼竟然掏出了传说中的「{0}」！！今天欧气爆棚啦(・ω<)";
        }
        else if (roll < 0.14)
        {
            var pick = RareGifts[Game1.random.Next(RareGifts.Length)];
            gift = ItemRegistry.Create(pick.id, Game1.random.Next(pick.minQty, pick.maxQty + 1));
            template = RareLines[Game1.random.Next(RareLines.Length)];
        }
        else if (roll < 0.42)
        {
            var pick = OceanGifts[Game1.random.Next(OceanGifts.Length)];
            gift = ItemRegistry.Create(pick.id, Game1.random.Next(pick.minQty, pick.maxQty + 1));
            template = OceanLines[Game1.random.Next(OceanLines.Length)];
        }
        else
        {
            var pick = CommonGifts[Game1.random.Next(CommonGifts.Length)];
            gift = ItemRegistry.Create(pick.id, Game1.random.Next(pick.minQty, pick.maxQty + 1));
            template = CommonLines[Game1.random.Next(CommonLines.Length)];
        }

        if (gift == null)
            return (false, null);

        // Toss the real item onto the ground toward the player with Stardew debris physics!
        Vector2 originPx = new(npc.Position.X + 32f, npc.Position.Y + 32f);
        int throwDir = GetDirectionToward(npc.TilePoint, Game1.player.TilePoint);
        Game1.createItemDebris(gift, originPx, throwDir, loc);

        npc.doEmote(20); // Heart emote
        npc.jump();
        loc.playSound("throw", npc.Tile);
        loc.playSound("reward", npc.Tile);

        giftsDroppedToday++;
        string label = gift.Stack > 1 ? $"{gift.DisplayName} x{gift.Stack}" : gift.DisplayName;
        return (true, string.Format(template, label));
    }

    private static int GetDirectionToward(Point from, Point to)
    {
        int dx = to.X - from.X;
        int dy = to.Y - from.Y;
        if (Math.Abs(dx) >= Math.Abs(dy))
            return dx >= 0 ? 1 : 3;
        return dy >= 0 ? 2 : 0;
    }
}
