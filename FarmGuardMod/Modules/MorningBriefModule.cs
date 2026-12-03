using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;

namespace FarmGuardMod.Modules;

public sealed class MorningBriefData
{
    public string DayOfWeek { get; set; } = "周一";
    public string LuckText { get; set; } = "";
    public string TomorrowWeather { get; set; } = "晴天";
    public string? BirthdayNpc { get; set; }
    public List<string> BirthdayLovedGifts { get; set; } = new();
    public List<string> OwnedLovedGifts { get; set; } = new();
    public string? TodayFestival { get; set; }
    public string? TomorrowFestival { get; set; }
    public Dictionary<string, string> ShopStatus { get; set; } = new();
    public List<string> MissingBundleItems { get; set; } = new();
    public string SummaryText { get; set; } = "";
}

public static class MorningBriefModule
{
    private static readonly string[] WeekdaysZh = { "周一", "周二", "周三", "周四", "周五", "周六", "周日" };

    public static MorningBriefData Build(Farm? farm)
    {
        int dow = Math.Max(0, (Game1.dayOfMonth - 1) % 7);
        bool ccComplete = Game1.MasterPlayer?.hasCompletedCommunityCenter() ?? false;

        var data = new MorningBriefData
        {
            DayOfWeek = WeekdaysZh[dow],
            LuckText = DescribeDailyLuck(Game1.player?.DailyLuck ?? 0.0),
            TomorrowWeather = DescribeWeather(Game1.weatherForTomorrow),
            TodayFestival = GetFestivalName(Game1.currentSeason ?? "spring", Game1.dayOfMonth),
            TomorrowFestival = GetFestivalName(Game1.currentSeason ?? "spring", Game1.dayOfMonth + 1),
            ShopStatus = BuildShopStatus(dow, ccComplete),
            MissingBundleItems = ScanMissingBundles(maxItems: 10)
        };

        // Birthday + Loved Gifts radar
        try
        {
            NPC? bdayNpc = Utility.getTodaysBirthdayNPC();
            if (bdayNpc != null)
            {
                data.BirthdayNpc = string.IsNullOrWhiteSpace(bdayNpc.displayName) ? bdayNpc.Name : bdayNpc.displayName;
                List<string> lovedIds = GetLovedGiftIds(bdayNpc.Name);
                foreach (string id in lovedIds.Take(6))
                {
                    var itemData = ItemRegistry.GetData(id);
                    if (itemData != null && !string.IsNullOrWhiteSpace(itemData.DisplayName))
                        data.BirthdayLovedGifts.Add(itemData.DisplayName);
                }

                var ownedMap = CollectPlayerAndChestItemIds(farm);
                foreach (string id in lovedIds)
                {
                    if (ownedMap.TryGetValue(id, out string? where))
                    {
                        string disp = ItemRegistry.GetData(id)?.DisplayName ?? id;
                        data.OwnedLovedGifts.Add($"{disp}({where})");
                    }
                }
            }
        }
        catch
        {
            // Keep brief resilient if modded NPC has unusual gift data
        }

        // Compose concise, readable morning greeting for chatbox
        var parts = new List<string>
        {
            $"早安！今天是{SeasonZh(Game1.currentSeason)}第{Game1.dayOfMonth}日（{data.DayOfWeek}），运势：{data.LuckText}，明日天气：{data.TomorrowWeather}。"
        };

        if (!string.IsNullOrEmpty(data.TodayFestival))
            parts.Add($"今天有节日「{data.TodayFestival}」，别错过啦！");
        else if (!string.IsNullOrEmpty(data.TomorrowFestival))
            parts.Add($"明天是「{data.TomorrowFestival}」，可以提前准备哦。");

        if (!string.IsNullOrEmpty(data.BirthdayNpc))
        {
            string ownedNote = data.OwnedLovedGifts.Count > 0
                ? $" 你手头正好有最爱礼物：{string.Join("、", data.OwnedLovedGifts.Take(3))}！"
                : (data.BirthdayLovedGifts.Count > 0
                    ? $" TA最爱：{string.Join("、", data.BirthdayLovedGifts.Take(3))}。"
                    : "");
            parts.Add($"今天是 {data.BirthdayNpc} 的生日！{ownedNote}");
        }

        if (data.MissingBundleItems.Count > 0)
            parts.Add($"社区中心献祭待交：{string.Join("、", data.MissingBundleItems.Take(5))}。");

        data.SummaryText = string.Join(" ", parts);
        return data;
    }

    public static bool IsPierreOpenNow(out string reason)
    {
        int dow = Math.Max(0, (Game1.dayOfMonth - 1) % 7);
        bool ccComplete = Game1.MasterPlayer?.hasCompletedCommunityCenter() ?? false;
        if (Utility.isFestivalDay(Game1.dayOfMonth, Game1.season))
        {
            reason = "今天是节日，皮埃尔杂货店歇业啦！";
            return false;
        }
        if (dow == 2 && !ccComplete)
        {
            reason = "今天是周三，皮埃尔杂货店例行关门（完成社区中心后才会周三开门）！";
            return false;
        }
        if (Game1.timeOfDay < 900 || Game1.timeOfDay >= 1700)
        {
            reason = $"现在是 {Game1.timeOfDay / 100:D2}:{Game1.timeOfDay % 100:D2}，皮埃尔杂货店营业时间是 09:00–17:00。";
            return false;
        }
        reason = "营业中 (09:00-17:00)";
        return true;
    }

    private static Dictionary<string, string> BuildShopStatus(int dow, bool ccComplete)
    {
        return new Dictionary<string, string>
        {
            ["皮埃尔杂货店"] = (dow == 2 && !ccComplete) ? "今日关门(周三休)" : "09:00-17:00营业",
            ["玛妮牧场"] = (dow == 0 || dow == 1) ? "今日关门(周一/二休)" : "09:00-16:00营业",
            ["罗宾木匠店"] = dow == 1 ? "今日关门(周二休)" : (dow == 4 ? "09:00-16:00(周五早退)" : "09:00-17:00营业"),
            ["克林特铁匠铺"] = (dow == 4 && ccComplete) ? "今日关门(周五休)" : "09:00-16:00营业",
            ["威利鱼店"] = (dow == 5 && !Game1.isRaining) ? "今日关门(晴天周六休)" : "09:00-17:00营业"
        };
    }

    private static List<string> GetLovedGiftIds(string npcName)
    {
        var ids = new List<string>();
        if (Game1.NPCGiftTastes == null || !Game1.NPCGiftTastes.TryGetValue(npcName, out string? raw) || string.IsNullOrEmpty(raw))
            return ids;

        string[] sections = raw.Split('/');
        if (sections.Length > 1)
        {
            foreach (string token in sections[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!token.StartsWith('-')) // skip category IDs for exact item lookup
                    ids.Add(token);
            }
        }
        return ids;
    }

    private static Dictionary<string, string> CollectPlayerAndChestItemIds(Farm? farm)
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Game1.player != null)
        {
            foreach (Item? item in Game1.player.Items)
            {
                if (item != null && !string.IsNullOrEmpty(item.ItemId))
                    found[item.ItemId] = "背包";
            }
        }
        if (farm != null)
        {
            foreach (var obj in farm.objects.Values)
            {
                if (obj is not Chest chest || !chest.playerChest.Value)
                    continue;
                foreach (Item? item in chest.Items)
                {
                    if (item != null && !string.IsNullOrEmpty(item.ItemId) && !found.ContainsKey(item.ItemId))
                        found[item.ItemId] = "农场箱子";
                }
            }
        }
        return found;
    }

    private static List<string> ScanMissingBundles(int maxItems)
    {
        var missing = new List<string>();
        try
        {
            if (Game1.getLocationFromName("CommunityCenter") is not CommunityCenter cc)
                return missing;
            if (Game1.MasterPlayer?.hasCompletedCommunityCenter() == true)
                return missing;

            var bundleData = Game1.netWorldState.Value.BundleData;
            foreach (var kv in bundleData)
            {
                string[] keyParts = kv.Key.Split('/');
                if (keyParts.Length < 2 || !int.TryParse(keyParts[1], out int bundleId))
                    continue;
                if (!cc.bundles.TryGetValue(bundleId, out bool[]? completedSlots) || completedSlots == null)
                    continue;

                string[] fields = kv.Value.Split('/');
                if (fields.Length < 3)
                    continue;

                int required = fields.Length > 4 && int.TryParse(fields[4], out int reqParsed)
                    ? reqParsed
                    : completedSlots.Length;
                int done = completedSlots.Count(b => b);
                if (done >= required)
                    continue;

                string[] itemTokens = fields[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i + 2 < itemTokens.Length; i += 3)
                {
                    int slotIdx = i / 3;
                    if (slotIdx < completedSlots.Length && completedSlots[slotIdx])
                        continue;
                    string itemId = itemTokens[i];
                    if (itemId == "-1")
                        continue; // Gold bundle
                    string disp = ItemRegistry.GetData(itemId)?.DisplayName ?? "";
                    if (!string.IsNullOrWhiteSpace(disp) && !missing.Contains(disp))
                    {
                        missing.Add(disp);
                        if (missing.Count >= maxItems)
                            return missing;
                    }
                }
            }
        }
        catch
        {
            // Ignore if Joja route or uninitialized CC
        }
        return missing;
    }

    private static string? GetFestivalName(string season, int day)
    {
        if (day < 1 || day > 28)
            return null;
        try
        {
            var dates = DataLoader.Festivals_FestivalDates(Game1.content);
            if (dates != null && dates.TryGetValue($"{season}{day}", out string? name))
                return name;
        }
        catch
        {
            // Optional festival data
        }
        return null;
    }

    private static string DescribeDailyLuck(double luck)
    {
        if (luck >= 0.07) return "大吉(超好运)";
        if (luck >= 0.02) return "小吉";
        if (luck >= -0.02) return "平";
        if (luck >= -0.07) return "小凶";
        return "大凶";
    }

    private static string DescribeWeather(string? weather)
    {
        return (weather ?? "Sun") switch
        {
            "Rain" => "下雨(明天不用浇水!)",
            "Storm" => "雷雨",
            "GreenRain" => "绿雨",
            "Snow" => "下雪",
            "Wind" => "微风",
            "Festival" => "晴天(节日)",
            _ => "晴天"
        };
    }

    private static string SeasonZh(string? s)
    {
        return (s ?? "spring").ToLowerInvariant() switch
        {
            "spring" => "春季",
            "summer" => "夏季",
            "fall" => "秋季",
            "winter" => "冬季",
            _ => s ?? ""
        };
    }
}
