using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;

namespace FarmGuardMod.Modules;

public sealed class MachineSummary
{
    public int ReadyCount { get; set; }
    public int IdleCount { get; set; }
    public int WorkingCount { get; set; }
    public Dictionary<string, int> ReadyByType { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool HasWork(bool autoRefill) => ReadyCount > 0 || (autoRefill && IdleCount > 0);
}

public sealed class MachineSweepResult
{
    public int Harvested { get; set; }
    public int Refilled { get; set; }
}

public static class MachineModule
{
    // Supported Stardew 1.6 big-craftable machine ItemIds -> logical group
    private static readonly Dictionary<string, string> MachineGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        ["12"] = "keg",
        ["15"] = "jar",
        ["24"] = "mayo",
        ["16"] = "cheese",
        ["13"] = "furnace",
        ["HeavyFurnace"] = "furnace",
        ["105"] = "tapper",
        ["264"] = "tapper",
        ["17"] = "loom",
        ["19"] = "oil",
        ["10"] = "beehouse",
        ["Dehydrator"] = "dehydrator",
        ["FishSmoker"] = "smoker"
    };

    // Default safe whitelist item IDs per machine group
    private static readonly HashSet<string> DefaultMayoIds = new() { "176", "174", "180", "182", "442" }; // Eggs
    private static readonly HashSet<string> DefaultCheeseIds = new() { "184", "186", "436", "438" };      // Milks
    private static readonly HashSet<string> DefaultFurnaceIds = new() { "378", "380", "384", "386", "80" }; // Ores & Quartz
    private static readonly HashSet<string> DefaultLoomIds = new() { "440" };                               // Wool
    private static readonly HashSet<string> DefaultOilIds = new() { "430", "270", "421", "431" };           // Truffle/Corn/Sunflower
    private static readonly HashSet<string> DefaultKegJarIds = new()
    {
        "304", "262", "433", "258", "282", "454", "268", "254", "276",
        "256", "192", "400", "636", "613", "638", "634", "635", "637", "398"
    };

    public static MachineSummary Scan(Farm farm)
    {
        var summary = new MachineSummary();
        foreach (GameLocation loc in GetMachineLocations(farm))
        {
            foreach (var pair in loc.objects.Pairs)
            {
                StardewValley.Object obj = pair.Value;
                if (!TryGetMachineGroup(obj, out string group))
                    continue;

                if (obj.readyForHarvest.Value && obj.heldObject.Value != null)
                {
                    summary.ReadyCount++;
                    string label = string.IsNullOrWhiteSpace(obj.DisplayName) ? group : obj.DisplayName;
                    summary.ReadyByType[label] = summary.ReadyByType.TryGetValue(label, out int c) ? c + 1 : 1;
                }
                else if (obj.heldObject.Value != null)
                {
                    summary.WorkingCount++;
                }
                else if (group is not ("tapper" or "beehouse"))
                {
                    summary.IdleCount++;
                }
            }
        }
        return summary;
    }

    public static Point? FindMachineAnchorTile(Farm farm)
    {
        foreach (var pair in farm.objects.Pairs)
        {
            if (TryGetMachineGroup(pair.Value, out _) && pair.Value.readyForHarvest.Value)
                return new Point((int)pair.Key.X, (int)pair.Key.Y);
        }

        foreach (Building b in farm.buildings)
        {
            if (b.indoors.Value == null) continue;
            bool hasMachine = b.indoors.Value.objects.Values.Any(o => TryGetMachineGroup(o, out _));
            if (hasMachine)
            {
                Point door = b.getPointForHumanDoor();
                return new Point(door.X, door.Y + 1);
            }
        }

        foreach (var pair in farm.objects.Pairs)
        {
            if (TryGetMachineGroup(pair.Value, out _))
                return new Point((int)pair.Key.X, (int)pair.Key.Y);
        }
        return null;
    }

    public static MachineSweepResult PerformSweep(
        Farm farm,
        ModConfig config,
        Action<Item> addToBag,
        bool allowRefill)
    {
        var res = new MachineSweepResult();
        List<Chest> sourceChests = CollectSourceChests(farm);

        foreach (GameLocation loc in GetMachineLocations(farm))
        {
            foreach (var pair in loc.objects.Pairs)
            {
                StardewValley.Object machine = pair.Value;
                if (!TryGetMachineGroup(machine, out string group))
                    continue;

                // 1. Collect ready output
                if (machine.readyForHarvest.Value && machine.heldObject.Value != null)
                {
                    Item output = machine.heldObject.Value;
                    machine.heldObject.Value = null;
                    machine.readyForHarvest.Value = false;
                    machine.MinutesUntilReady = 0;
                    addToBag(output);
                    res.Harvested++;

                    if (group == "tapper" && loc.terrainFeatures.TryGetValue(pair.Key, out TerrainFeature tf) && tf is Tree tree)
                    {
                        tree.UpdateTapperProduct(machine);
                    }
                    else if (group == "beehouse")
                    {
                        machine.MinutesUntilReady = Utility.CalculateMinutesUntilMorning(Game1.timeOfDay, 4);
                    }
                }

                // 2. Auto-refill idle machines from Farm/Shed chests strictly obeying whitelist
                if (allowRefill && config.AutoRefillMachines && machine.heldObject.Value == null && group is not ("tapper" or "beehouse"))
                {
                    if (TryRefillMachineFromChests(machine, group, sourceChests, config))
                        res.Refilled++;
                }
            }
        }

        return res;
    }

    public static string UpdateWhitelist(ModConfig config, string operation, string itemName)
    {
        string clean = (itemName ?? "").Trim();
        string op = (operation ?? "").Trim().ToLowerInvariant();

        if (op == "allow_high_quality")
        {
            config.SkipHighQualityRefill = false;
            return "好嘞！以后金星和紫星品质也会纳入白名单自动加工。";
        }
        if (op == "skip_high_quality")
        {
            config.SkipHighQualityRefill = true;
            return "收到！已开启保护，默认跳过金星和紫星品质，留着给你卖或献祭。";
        }
        if (op == "reset")
        {
            config.MachineWhitelistAllow.Clear();
            config.MachineWhitelistDeny.Clear();
            config.SkipHighQualityRefill = true;
            return "已将加工白名单恢复为默认安全配置！";
        }

        if (string.IsNullOrWhiteSpace(clean))
            return "请告诉我具体的物品名字哦~";

        if (op == "add")
        {
            config.MachineWhitelistDeny.RemoveAll(x => x.Equals(clean, StringComparison.OrdinalIgnoreCase));
            if (!config.MachineWhitelistAllow.Any(x => x.Equals(clean, StringComparison.OrdinalIgnoreCase)))
                config.MachineWhitelistAllow.Add(clean);
            return $"记住啦！已把「{clean}」加入自动加工白名单。";
        }

        if (op == "remove")
        {
            config.MachineWhitelistAllow.RemoveAll(x => x.Equals(clean, StringComparison.OrdinalIgnoreCase));
            if (!config.MachineWhitelistDeny.Any(x => x.Equals(clean, StringComparison.OrdinalIgnoreCase)))
                config.MachineWhitelistDeny.Add(clean);
            return $"明白！已把「{clean}」移出加工白名单，以后绝不自动加工它。";
        }

        return "未识别的白名单修改操作。";
    }

    private static bool TryRefillMachineFromChests(
        StardewValley.Object machine,
        string group,
        List<Chest> chests,
        ModConfig config)
    {
        var machineData = machine.GetMachineData();
        if (machineData == null)
            return false;

        // Special check for Furnace: needs Coal (382) + 5 ore (or 1 quartz)
        bool isFurnace = group == "furnace";

        foreach (Chest chest in chests)
        {
            for (int i = 0; i < chest.Items.Count; i++)
            {
                Item? item = chest.Items[i];
                if (item == null || item.Stack <= 0)
                    continue;
                if (!IsAllowedByWhitelist(group, item, config))
                    continue;

                if (isFurnace)
                {
                    int neededOre = item.ItemId == "80" ? 1 : 5;
                    if (item.Stack < neededOre)
                        continue;
                    if (!HasCoalInChests(chests))
                        return false;
                }

                // Probe Stardew 1.6 official machine recipe before consuming
                Item singleCopy = item.getOne();
                singleCopy.Stack = item.Stack;
                bool canAccept = machine.PlaceInMachine(machineData, singleCopy, probe: true, who: Game1.player);
                if (!canAccept)
                    continue;

                if (isFurnace)
                {
                    // PlaceInMachine checks who.Items for Coal fuel, so temporarily supply 1 coal or deduct directly
                    if (!ConsumeCoalFromChests(chests))
                        return false;
                    // Temporarily put 1 coal in player inventory only if player doesn't have one so PlaceInMachine succeeds cleanly
                    bool gaveTempCoal = false;
                    if (!Game1.player.Items.ContainsId("(O)382", 1))
                    {
                        Item tempCoal = ItemRegistry.Create("(O)382", 1);
                        gaveTempCoal = Game1.player.addItemToInventoryBool(tempCoal, makeActiveObject: false);
                        if (!gaveTempCoal)
                        {
                            // Refund coal back to chest if player inventory is completely full
                            chest.addItem(ItemRegistry.Create("(O)382", 1));
                            return false;
                        }
                    }

                    bool placed = machine.PlaceInMachine(machineData, item, probe: false, who: Game1.player);
                    if (item.Stack <= 0)
                        chest.Items[i] = null;
                    if (placed)
                    {
                        // If player already had coal, PlaceInMachine consumed player's coal, so return the chest's coal to player
                        if (!gaveTempCoal)
                            Game1.player.addItemToInventoryBool(ItemRegistry.Create("(O)382", 1), makeActiveObject: false);
                        return true;
                    }
                    else
                    {
                        // Refund on unexpected failure
                        if (gaveTempCoal)
                            Game1.player.Items.ReduceId("(O)382", 1);
                        chest.addItem(ItemRegistry.Create("(O)382", 1));
                        continue;
                    }
                }
                else
                {
                    bool placed = machine.PlaceInMachine(machineData, item, probe: false, who: Game1.player);
                    if (item.Stack <= 0)
                        chest.Items[i] = null;
                    if (placed)
                        return true;
                }
            }
        }
        return false;
    }

    public static bool IsAllowedByWhitelist(string group, Item item, ModConfig config)
    {
        string disp = (item.DisplayName ?? "").Trim();
        string name = (item.Name ?? "").Trim();

        // 1. Explicit deny always wins
        foreach (string deny in config.MachineWhitelistDeny)
        {
            if (MatchesName(disp, name, deny))
                return false;
        }

        // 2. Explicit user allow overrides default quality/list limits
        foreach (string allow in config.MachineWhitelistAllow)
        {
            if (MatchesName(disp, name, allow))
                return true;
        }

        // 3. Default safe whitelist protects Gold/Iridium items when SkipHighQualityRefill is enabled
        if (config.SkipHighQualityRefill && item.Quality >= 2)
            return false;

        string id = item.ItemId ?? "";
        return group switch
        {
            "mayo" => DefaultMayoIds.Contains(id),
            "cheese" => DefaultCheeseIds.Contains(id),
            "furnace" => DefaultFurnaceIds.Contains(id),
            "loom" => DefaultLoomIds.Contains(id),
            "oil" => DefaultOilIds.Contains(id),
            "keg" or "jar" or "dehydrator" => DefaultKegJarIds.Contains(id),
            _ => false
        };
    }

    private static bool MatchesName(string displayName, string internalName, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return false;
        string q = query.Trim();
        return (!string.IsNullOrEmpty(displayName) && displayName.Contains(q, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(internalName) && internalName.Contains(q, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasCoalInChests(List<Chest> chests)
    {
        return chests.Any(c => c.Items.Any(i => i != null && i.ItemId == "382" && i.Stack > 0));
    }

    private static bool ConsumeCoalFromChests(List<Chest> chests)
    {
        foreach (Chest c in chests)
        {
            for (int i = 0; i < c.Items.Count; i++)
            {
                Item? it = c.Items[i];
                if (it != null && it.ItemId == "382" && it.Stack > 0)
                {
                    it.Stack--;
                    if (it.Stack <= 0)
                        c.Items[i] = null;
                    return true;
                }
            }
        }
        return false;
    }

    private static List<Chest> CollectSourceChests(Farm farm)
    {
        var list = new List<Chest>();
        foreach (GameLocation loc in GetMachineLocations(farm))
        {
            foreach (var obj in loc.objects.Values)
            {
                if (obj is Chest chest && chest.playerChest.Value)
                    list.Add(chest);
            }
        }
        return list;
    }

    private static IEnumerable<GameLocation> GetMachineLocations(Farm farm)
    {
        yield return farm;
        foreach (Building b in farm.buildings)
        {
            if (b.indoors.Value != null)
                yield return b.indoors.Value;
        }
        GameLocation? greenhouse = Game1.getLocationFromName("Greenhouse");
        if (greenhouse != null)
            yield return greenhouse;
    }

    private static bool TryGetMachineGroup(StardewValley.Object obj, out string group)
    {
        group = "";
        if (obj == null || !obj.bigCraftable.Value)
            return false;
        return MachineGroups.TryGetValue(obj.ItemId ?? "", out group!);
    }
}
