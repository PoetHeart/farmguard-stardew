using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGuardMod;

public sealed class TurnRequest
{
    [JsonPropertyName("utterance")]
    public string Utterance { get; set; } = "";

    [JsonPropertyName("state")]
    public FarmStateSnapshot State { get; set; } = new();
}

public sealed class FarmStateSnapshot
{
    [JsonPropertyName("day")]
    public int Day { get; set; }

    [JsonPropertyName("season")]
    public string Season { get; set; } = "spring";

    [JsonPropertyName("year")]
    public int Year { get; set; } = 1;

    [JsonPropertyName("time_of_day")]
    public int TimeOfDay { get; set; }

    [JsonPropertyName("time_str")]
    public string TimeStr { get; set; } = "06:00";

    [JsonPropertyName("weather")]
    public string Weather { get; set; } = "Sunny";

    [JsonPropertyName("location")]
    public string Location { get; set; } = "Farm";

    [JsonPropertyName("player_name")]
    public string PlayerName { get; set; } = "Farmer";

    [JsonPropertyName("player_tile")]
    public int[] PlayerTile { get; set; } = new[] { 0, 0 };

    [JsonPropertyName("player_energy")]
    public int PlayerEnergy { get; set; }

    [JsonPropertyName("player_money")]
    public int PlayerMoney { get; set; }

    [JsonPropertyName("player_inventory")]
    public Dictionary<string, int> PlayerInventory { get; set; } = new();

    [JsonPropertyName("companion_name")]
    public string CompanionName { get; set; } = "大肥鱼";

    [JsonPropertyName("companion_location")]
    public string CompanionLocation { get; set; } = "Farm";

    [JsonPropertyName("companion_tile")]
    public int[] CompanionTile { get; set; } = new[] { 0, 0 };

    [JsonPropertyName("companion_busy")]
    public bool CompanionBusy { get; set; }

    [JsonPropertyName("companion_current_task")]
    public string CompanionCurrentTask { get; set; } = "idle";

    [JsonPropertyName("auto_work_enabled")]
    public bool AutoWorkEnabled { get; set; } = true;

    [JsonPropertyName("follow_across_maps")]
    public bool FollowAcrossMaps { get; set; }

    [JsonPropertyName("forage_count_here")]
    public int ForageCountHere { get; set; }

    [JsonPropertyName("can_fish_here")]
    public bool CanFishHere { get; set; }

    [JsonPropertyName("fishing_state")]
    public FishingStateDto FishingState { get; set; } = new();

    [JsonPropertyName("mine_state")]
    public MineStateDto MineState { get; set; } = new();

    [JsonPropertyName("companion_bag")]
    public Dictionary<string, int> CompanionBag { get; set; } = new();

    [JsonPropertyName("plots")]
    public List<PlotSnapshot> Plots { get; set; } = new();

    [JsonPropertyName("debris")]
    public List<DebrisSnapshot> Debris { get; set; } = new();

    [JsonPropertyName("animals")]
    public AnimalSnapshot Animals { get; set; } = new();

    [JsonPropertyName("machines")]
    public MachineSnapshot Machines { get; set; } = new();

    [JsonPropertyName("machine_whitelist")]
    public MachineWhitelistSnapshot MachineWhitelist { get; set; } = new();

    [JsonPropertyName("calendar_brief")]
    public CalendarBriefSnapshot CalendarBrief { get; set; } = new();

    [JsonPropertyName("pierre_shop")]
    public PierreShopSnapshot PierreShop { get; set; } = new();

    [JsonPropertyName("available_seeds")]
    public List<AvailableSeedDto> AvailableSeeds { get; set; } = new();

    [JsonPropertyName("chests")]
    public List<ChestSnapshot> Chests { get; set; } = new();

    [JsonPropertyName("quests")]
    public List<QuestSnapshot> Quests { get; set; } = new();

    [JsonPropertyName("recent_chat")]
    public List<string> RecentChat { get; set; } = new();
}

public sealed class PlotSnapshot
{
    [JsonPropertyName("x")]
    public int X { get; set; }

    [JsonPropertyName("y")]
    public int Y { get; set; }

    [JsonPropertyName("crop_id")]
    public string CropId { get; set; } = "";

    [JsonPropertyName("crop_name")]
    public string CropName { get; set; } = "";

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("watered")]
    public bool Watered { get; set; }

    [JsonPropertyName("mature")]
    public bool Mature { get; set; }
}

public sealed class DebrisSnapshot
{
    [JsonPropertyName("x")]
    public int X { get; set; }

    [JsonPropertyName("y")]
    public int Y { get; set; }

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "";
}

public sealed class AnimalSnapshot
{
    [JsonPropertyName("total_animals")]
    public int TotalAnimals { get; set; }

    [JsonPropertyName("unpetted")]
    public int Unpetted { get; set; }

    [JsonPropertyName("milkable_or_shearable")]
    public int MilkableOrShearable { get; set; }

    [JsonPropertyName("ground_drops")]
    public int GroundDrops { get; set; }

    [JsonPropertyName("empty_troughs")]
    public int EmptyTroughs { get; set; }

    [JsonPropertyName("silo_hay")]
    public int SiloHay { get; set; }
}

public sealed class MachineSnapshot
{
    [JsonPropertyName("ready_count")]
    public int ReadyCount { get; set; }

    [JsonPropertyName("idle_count")]
    public int IdleCount { get; set; }

    [JsonPropertyName("working_count")]
    public int WorkingCount { get; set; }

    [JsonPropertyName("ready_by_type")]
    public Dictionary<string, int> ReadyByType { get; set; } = new();
}

public sealed class MachineWhitelistSnapshot
{
    [JsonPropertyName("auto_refill")]
    public bool AutoRefill { get; set; } = true;

    [JsonPropertyName("skip_high_quality")]
    public bool SkipHighQuality { get; set; } = true;

    [JsonPropertyName("allow")]
    public List<string> Allow { get; set; } = new();

    [JsonPropertyName("deny")]
    public List<string> Deny { get; set; } = new();
}

public sealed class CalendarBriefSnapshot
{
    [JsonPropertyName("day_of_week")]
    public string DayOfWeek { get; set; } = "周一";

    [JsonPropertyName("luck")]
    public string Luck { get; set; } = "";

    [JsonPropertyName("tomorrow_weather")]
    public string TomorrowWeather { get; set; } = "晴天";

    [JsonPropertyName("birthday_npc")]
    public string? BirthdayNpc { get; set; }

    [JsonPropertyName("birthday_loved_gifts")]
    public List<string> BirthdayLovedGifts { get; set; } = new();

    [JsonPropertyName("owned_loved_gifts")]
    public List<string> OwnedLovedGifts { get; set; } = new();

    [JsonPropertyName("today_festival")]
    public string? TodayFestival { get; set; }

    [JsonPropertyName("tomorrow_festival")]
    public string? TomorrowFestival { get; set; }

    [JsonPropertyName("shop_status")]
    public Dictionary<string, string> ShopStatus { get; set; } = new();

    [JsonPropertyName("missing_bundle_items")]
    public List<string> MissingBundleItems { get; set; } = new();
}

public sealed class PierreShopSnapshot
{
    [JsonPropertyName("open_now")]
    public bool OpenNow { get; set; }

    [JsonPropertyName("status_reason")]
    public string StatusReason { get; set; } = "";

    [JsonPropertyName("catalog")]
    public List<ShopItemSnapshot> Catalog { get; set; } = new();
}

public sealed class ShopItemSnapshot
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("price")]
    public int Price { get; set; }
}

public sealed class AvailableSeedDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("display_name")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("count")]
    public int Count { get; set; }
}

public sealed class FishingStateDto
{
    [JsonPropertyName("is_fishing")]
    public bool IsFishing { get; set; }

    [JsonPropertyName("caught_today")]
    public int CaughtToday { get; set; }

    [JsonPropertyName("cheat_count_today")]
    public int CheatCountToday { get; set; }

    [JsonPropertyName("recently_cheated")]
    public bool RecentlyCheated { get; set; }

    [JsonPropertyName("last_cheat_item")]
    public string LastCheatItem { get; set; } = "";

    [JsonPropertyName("last_caught_item")]
    public string LastCaughtItem { get; set; } = "";
}

public sealed class MineStateDto
{
    [JsonPropertyName("in_mine")]
    public bool InMine { get; set; }

    [JsonPropertyName("mine_level")]
    public int MineLevel { get; set; }

    [JsonPropertyName("nearby_monsters")]
    public int NearbyMonsters { get; set; }

    [JsonPropertyName("nearby_ore_nodes")]
    public int NearbyOreNodes { get; set; }

    [JsonPropertyName("player_health")]
    public int PlayerHealth { get; set; }

    [JsonPropertyName("player_max_health")]
    public int PlayerMaxHealth { get; set; }

    [JsonPropertyName("best_food_in_bag")]
    public string? BestFoodInBag { get; set; }
}

public sealed class ChestSnapshot
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("x")]
    public int X { get; set; }

    [JsonPropertyName("y")]
    public int Y { get; set; }

    [JsonPropertyName("free_slots")]
    public int FreeSlots { get; set; }

    [JsonPropertyName("items")]
    public Dictionary<string, int> Items { get; set; } = new();
}

public sealed class QuestSnapshot
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";
}

public sealed class TurnResponse
{
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("reply")]
    public string Reply { get; set; } = "";

    [JsonPropertyName("action")]
    public ResolvedAction Action { get; set; } = new();

    [JsonPropertyName("trace")]
    public TraceInfo? Trace { get; set; }
}

public sealed class ResolvedAction
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "none";

    [JsonPropertyName("crop")]
    public string? Crop { get; set; }

    [JsonPropertyName("kind")]
    public string? Kind { get; set; }

    [JsonPropertyName("enabled")]
    public bool? Enabled { get; set; }

    [JsonPropertyName("operation")]
    public string? Operation { get; set; }

    [JsonPropertyName("refill")]
    public bool? Refill { get; set; }

    [JsonPropertyName("item")]
    public string? Item { get; set; }

    [JsonPropertyName("qty")]
    public int? Qty { get; set; }

    [JsonPropertyName("area")]
    public string? Area { get; set; }

    [JsonPropertyName("use_fertilizer")]
    public bool? UseFertilizer { get; set; }

    [JsonPropertyName("chest_id")]
    public string? ChestId { get; set; }

    [JsonPropertyName("chest_tile")]
    public int[]? ChestTile { get; set; }

    [JsonPropertyName("targets")]
    public List<int[]>? Targets { get; set; }

    [JsonPropertyName("target")]
    public JsonElement? Target { get; set; }
}

public sealed class TraceInfo
{
    [JsonPropertyName("validator_passed")]
    public bool ValidatorPassed { get; set; }

    [JsonPropertyName("retried")]
    public bool Retried { get; set; }

    [JsonPropertyName("fallback_used")]
    public bool FallbackUsed { get; set; }

    [JsonPropertyName("total_latency_ms")]
    public double TotalLatencyMs { get; set; }
}
