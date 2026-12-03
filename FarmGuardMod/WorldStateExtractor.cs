using System;
using System.Collections.Generic;
using System.Linq;
using FarmGuardMod.Modules;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;

namespace FarmGuardMod;

public static class WorldStateExtractor
{
    public static FarmStateSnapshot Capture(
        CompanionController companion,
        ModConfig config,
        IReadOnlyList<string> recentChat)
    {
        Farm farm = Game1.getFarm();
        Farmer player = Game1.player;

        Point pTile = player.TilePoint;
        Point cTile = companion.GetTilePoint();

        var snap = new FarmStateSnapshot
        {
            Day = Game1.dayOfMonth,
            Season = Game1.currentSeason ?? "spring",
            Year = Game1.year,
            TimeOfDay = Game1.timeOfDay,
            TimeStr = FormatTime(Game1.timeOfDay),
            Weather = GetWeatherName(),
            Location = player.currentLocation?.Name ?? "Farm",
            PlayerName = player.Name ?? "Farmer",
            PlayerTile = new[] { pTile.X, pTile.Y },
            PlayerEnergy = (int)Math.Round(player.Stamina),
            PlayerMoney = player.Money,
            PlayerInventory = AggregateItems(player.Items),
            CompanionName = config.CompanionName,
            CompanionLocation = companion.CurrentLocationName,
            CompanionTile = new[] { cTile.X, cTile.Y },
            CompanionBusy = companion.IsBusy,
            CompanionCurrentTask = companion.CurrentTaskSummary,
            AutoWorkEnabled = companion.IsAutoWorkActive,
            FollowAcrossMaps = config.FollowAcrossMaps,
            CompanionBag = companion.GetBagSummary(),
            RecentChat = recentChat.TakeLast(8).ToList()
        };

        if (farm != null)
        {
            foreach (KeyValuePair<Vector2, TerrainFeature> pair in farm.terrainFeatures.Pairs)
            {
                if (pair.Value is not HoeDirt dirt || dirt.crop == null || dirt.crop.dead.Value)
                    continue;

                string harvestId = dirt.crop.indexOfHarvest.Value ?? "";
                var itemData = !string.IsNullOrEmpty(harvestId) ? ItemRegistry.GetData(harvestId) : null;
                string cropName = itemData?.InternalName ?? harvestId;
                string displayName = itemData?.DisplayName ?? cropName;

                snap.Plots.Add(new PlotSnapshot
                {
                    X = (int)pair.Key.X,
                    Y = (int)pair.Key.Y,
                    CropId = harvestId,
                    CropName = cropName,
                    DisplayName = displayName,
                    Watered = dirt.state.Value == HoeDirt.watered,
                    Mature = dirt.readyForHarvest()
                });
            }

            Point home = farm.GetMainFarmHouseEntry();
            int radius = Math.Max(10, config.AutoClearRadius);
            var debrisCandidates = new List<(float dist, DebrisSnapshot snap)>();

            foreach (KeyValuePair<Vector2, StardewValley.Object> pair in farm.objects.Pairs)
            {
                StardewValley.Object obj = pair.Value;
                if (obj is Chest chest && chest.playerChest.Value)
                {
                    int capacity = chest.GetActualCapacity();
                    int used = chest.Items.Count(i => i != null);
                    snap.Chests.Add(new ChestSnapshot
                    {
                        Id = $"chest_{(int)pair.Key.X}_{(int)pair.Key.Y}",
                        X = (int)pair.Key.X,
                        Y = (int)pair.Key.Y,
                        FreeSlots = Math.Max(0, capacity - used),
                        Items = AggregateItems(chest.Items)
                    });
                    continue;
                }

                string? kind = CompanionController.ClassifyClearableDebris(obj);
                if (kind == null)
                    continue;

                float dist = Vector2.Distance(pair.Key, new Vector2(home.X, home.Y));
                float distPlayer = player.currentLocation == farm ? Vector2.Distance(pair.Key, player.Tile) : float.MaxValue;
                if (dist <= radius || distPlayer <= 16f)
                {
                    debrisCandidates.Add((Math.Min(dist, distPlayer), new DebrisSnapshot
                    {
                        X = (int)pair.Key.X,
                        Y = (int)pair.Key.Y,
                        Kind = kind
                    }));
                }
            }

            foreach (var entry in debrisCandidates.OrderBy(d => d.dist).Take(120))
                snap.Debris.Add(entry.snap);

            AnimalCareSummary animalSummary = AnimalCareModule.Scan(farm);
            snap.Animals = new AnimalSnapshot
            {
                TotalAnimals = animalSummary.TotalAnimals,
                Unpetted = animalSummary.UnpettedCount,
                MilkableOrShearable = animalSummary.HarvestableToolAnimals,
                GroundDrops = animalSummary.GroundDropsCount,
                EmptyTroughs = animalSummary.EmptyTroughsCount,
                SiloHay = animalSummary.SiloHay
            };

            MachineSummary machineSummary = MachineModule.Scan(farm);
            snap.Machines = new MachineSnapshot
            {
                ReadyCount = machineSummary.ReadyCount,
                IdleCount = machineSummary.IdleCount,
                WorkingCount = machineSummary.WorkingCount,
                ReadyByType = machineSummary.ReadyByType
            };

            snap.AvailableSeeds = AutoPlantModule.ScanAvailableSeeds(farm, companion.RawBag)
                .Select(s => new AvailableSeedDto
                {
                    Id = s.ItemId,
                    Name = s.Name,
                    DisplayName = s.DisplayName,
                    Count = s.Count
                })
                .ToList();
        }

        snap.MachineWhitelist = new MachineWhitelistSnapshot
        {
            AutoRefill = config.AutoRefillMachines,
            SkipHighQuality = config.SkipHighQualityRefill,
            Allow = new List<string>(config.MachineWhitelistAllow),
            Deny = new List<string>(config.MachineWhitelistDeny)
        };

        MorningBriefData brief = MorningBriefModule.Build(farm);
        snap.CalendarBrief = new CalendarBriefSnapshot
        {
            DayOfWeek = brief.DayOfWeek,
            Luck = brief.LuckText,
            TomorrowWeather = brief.TomorrowWeather,
            BirthdayNpc = brief.BirthdayNpc,
            BirthdayLovedGifts = brief.BirthdayLovedGifts,
            OwnedLovedGifts = brief.OwnedLovedGifts,
            TodayFestival = brief.TodayFestival,
            TomorrowFestival = brief.TomorrowFestival,
            ShopStatus = brief.ShopStatus,
            MissingBundleItems = brief.MissingBundleItems
        };

        bool pierreOpen = MorningBriefModule.IsPierreOpenNow(out string pierreReason);
        snap.PierreShop = new PierreShopSnapshot
        {
            OpenNow = pierreOpen,
            StatusReason = pierreReason,
            Catalog = ErrandShopModule.GetCurrentSeasonCatalog()
                .Select(c => new ShopItemSnapshot
                {
                    Id = c.ItemId,
                    Name = c.InternalName,
                    DisplayName = c.DisplayName,
                    Price = c.Price
                })
                .ToList()
        };

        GameLocation? playerLoc = player.currentLocation;
        if (playerLoc != null)
        {
            snap.ForageCountHere = ExplorationModule.ScanForageTargets(playerLoc, config.AutoTrashCans).Count;
            snap.CanFishHere = WhaleFishingModule.FindNearbyWaterSpot(
                playerLoc, player.TilePoint, CompanionController.IsLocationTileWalkable, out _, out _);
        }

        WhaleFishingState fState = companion.FishingState;
        snap.FishingState = new FishingStateDto
        {
            IsFishing = fState.IsFishing,
            CaughtToday = fState.CaughtToday,
            CheatCountToday = fState.CheatCountToday,
            RecentlyCheated = fState.RecentlyCheated,
            LastCheatItem = fState.LastCheatItem,
            LastCaughtItem = fState.LastCaughtItem
        };

        MineStatusSnapshot mState = MineEscortModule.Scan(playerLoc);
        snap.MineState = new MineStateDto
        {
            InMine = mState.InMine,
            MineLevel = mState.MineLevel,
            NearbyMonsters = mState.NearbyMonsters,
            NearbyOreNodes = mState.NearbyOreNodes,
            PlayerHealth = mState.PlayerHealth,
            PlayerMaxHealth = mState.PlayerMaxHealth,
            BestFoodInBag = mState.BestFoodInBag
        };

        int qIdx = 0;
        foreach (var quest in player.questLog)
        {
            if (quest == null || quest.completed.Value)
                continue;
            snap.Quests.Add(new QuestSnapshot
            {
                Id = $"q_{qIdx++}",
                Title = quest.questTitle ?? "",
                Description = quest.questDescription ?? ""
            });
        }

        return snap;
    }

    private static Dictionary<string, int> AggregateItems(IEnumerable<Item?> items)
    {
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (Item? item in items)
        {
            if (item == null || item.Stack <= 0)
                continue;
            string name = string.IsNullOrWhiteSpace(item.DisplayName) ? item.Name : item.DisplayName;
            if (string.IsNullOrWhiteSpace(name))
                continue;
            dict[name] = dict.TryGetValue(name, out int cur) ? cur + item.Stack : item.Stack;
        }
        return dict;
    }

    private static string FormatTime(int timeOfDay)
    {
        int hour = (timeOfDay / 100) % 24;
        int minute = timeOfDay % 100;
        return $"{hour:D2}:{minute:D2}";
    }

    private static string GetWeatherName()
    {
        if (Game1.isLightning) return "Stormy";
        if (Game1.isRaining) return "Rainy";
        if (Game1.isSnowing) return "Snowy";
        if (Game1.isDebrisWeather) return "Windy";
        return "Sunny";
    }
}
