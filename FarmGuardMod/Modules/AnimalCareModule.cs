using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData.FarmAnimals;
using StardewValley.Objects;

namespace FarmGuardMod.Modules;

public sealed class AnimalCareSummary
{
    public int TotalAnimals { get; set; }
    public int UnpettedCount { get; set; }
    public int HarvestableToolAnimals { get; set; }
    public int GroundDropsCount { get; set; }
    public int EmptyTroughsCount { get; set; }
    public int SiloHay { get; set; }

    public bool HasWork =>
        UnpettedCount > 0 ||
        HarvestableToolAnimals > 0 ||
        GroundDropsCount > 0 ||
        (EmptyTroughsCount > 0 && SiloHay > 0);
}

public sealed class AnimalCareResult
{
    public int Petted { get; set; }
    public int FedTroughs { get; set; }
    public int MilkedOrSheared { get; set; }
    public int PickedDrops { get; set; }

    public int TotalActions => Petted + FedTroughs + MilkedOrSheared + PickedDrops;
}

public static class AnimalCareModule
{
    public static AnimalCareSummary Scan(Farm farm)
    {
        var summary = new AnimalCareSummary
        {
            SiloHay = farm.piecesOfHay.Value
        };

        // Outdoor animals on Farm
        foreach (FarmAnimal animal in farm.animals.Values)
            CountAnimal(animal, summary);

        // Outdoor Truffles on Farm
        foreach (var pair in farm.objects.Pairs)
        {
            if (IsOutdoorAnimalDrop(pair.Value))
                summary.GroundDropsCount++;
        }

        // Inside Coops & Barns
        foreach (Building b in farm.buildings)
        {
            if (b.indoors.Value is not AnimalHouse house)
                continue;

            foreach (FarmAnimal animal in house.animals.Values)
                CountAnimal(animal, summary);

            foreach (var pair in house.objects.Pairs)
            {
                if (IsIndoorAnimalDrop(pair.Value))
                    summary.GroundDropsCount++;
            }

            summary.EmptyTroughsCount += CountEmptyTroughs(house);
        }

        return summary;
    }

    public static Point? FindCareAnchorTile(Farm farm)
    {
        // Prefer first Coop/Barn door so 大肥鱼 visibly walks over to the animal building
        foreach (Building b in farm.buildings)
        {
            if (b.indoors.Value is AnimalHouse)
            {
                Point door = b.getPointForHumanDoor();
                return new Point(door.X, door.Y + 1);
            }
        }

        FarmAnimal? firstOutdoor = farm.animals.Values.FirstOrDefault();
        if (firstOutdoor != null)
            return firstOutdoor.TilePoint;

        return null;
    }

    public static AnimalCareResult PerformSweep(Farm farm, Action<Item> addToBag)
    {
        var res = new AnimalCareResult();

        // 1. Outdoor animals on Farm
        foreach (FarmAnimal animal in farm.animals.Values)
            TendSingleAnimal(animal, farm, addToBag, res);

        // 2. Outdoor Truffles on Farm
        var outdoorKeys = farm.objects.Pairs
            .Where(p => IsOutdoorAnimalDrop(p.Value))
            .Select(p => p.Key)
            .ToList();
        foreach (Vector2 key in outdoorKeys)
        {
            if (farm.objects.TryGetValue(key, out StardewValley.Object obj))
            {
                farm.objects.Remove(key);
                addToBag(obj);
                res.PickedDrops++;
            }
        }

        // 3. Indoor Coops & Barns
        foreach (Building b in farm.buildings)
        {
            if (b.indoors.Value is not AnimalHouse house)
                continue;

            foreach (FarmAnimal animal in house.animals.Values)
                TendSingleAnimal(animal, house, addToBag, res);

            // Feed hay into empty troughs from Silo
            if (farm.piecesOfHay.Value > 0)
            {
                int mapW = house.map.Layers[0].LayerWidth;
                int mapH = house.map.Layers[0].LayerHeight;
                for (int x = 0; x < mapW && farm.piecesOfHay.Value > 0; x++)
                {
                    for (int y = 0; y < mapH && farm.piecesOfHay.Value > 0; y++)
                    {
                        if (house.doesTileHaveProperty(x, y, "Trough", "Back") == null)
                            continue;
                        Vector2 tile = new(x, y);
                        if (house.objects.ContainsKey(tile))
                            continue;
                        StardewValley.Object hay = ItemRegistry.Create<StardewValley.Object>("(O)178");
                        house.objects.Add(tile, hay);
                        farm.piecesOfHay.Value--;
                        res.FedTroughs++;
                    }
                }
            }

            // Pick up eggs, duck feathers, wool, rabbit's foot inside Coop/Barn
            var indoorKeys = house.objects.Pairs
                .Where(p => IsIndoorAnimalDrop(p.Value))
                .Select(p => p.Key)
                .ToList();
            foreach (Vector2 key in indoorKeys)
            {
                if (house.objects.TryGetValue(key, out StardewValley.Object obj))
                {
                    house.objects.Remove(key);
                    addToBag(obj);
                    res.PickedDrops++;
                }
            }
        }

        return res;
    }

    private static void CountAnimal(FarmAnimal animal, AnimalCareSummary summary)
    {
        if (animal == null)
            return;
        summary.TotalAnimals++;
        if (!animal.wasPet.Value)
            summary.UnpettedCount++;
        if (CanMilkOrShear(animal))
            summary.HarvestableToolAnimals++;
    }

    private static void TendSingleAnimal(
        FarmAnimal animal,
        GameLocation loc,
        Action<Item> addToBag,
        AnimalCareResult res)
    {
        if (animal == null)
            return;

        if (!animal.wasPet.Value)
        {
            animal.wasPet.Value = true;
            animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + 15);
            animal.happiness.Value = (byte)Math.Min(255, animal.happiness.Value + 30);
            animal.doEmote(20); // Heart emote
            if (Game1.player.currentLocation == loc)
                animal.makeSound();
            res.Petted++;
        }

        if (CanMilkOrShear(animal))
        {
            string produceId = animal.currentProduce.Value;
            int quality = animal.produceQuality.Value;
            Item produce = ItemRegistry.Create(produceId, 1, quality);
            animal.currentProduce.Value = null;
            animal.friendshipTowardFarmer.Value = Math.Min(1000, animal.friendshipTowardFarmer.Value + 5);
            addToBag(produce);
            res.MilkedOrSheared++;
        }
    }

    private static bool CanMilkOrShear(FarmAnimal animal)
    {
        if (string.IsNullOrEmpty(animal.currentProduce.Value))
            return false;
        return animal.GetHarvestType() == FarmAnimalHarvestType.HarvestWithTool;
    }

    private static bool IsOutdoorAnimalDrop(StardewValley.Object obj)
    {
        // Truffle (430) dug up by pigs on Farm
        return obj != null && !obj.bigCraftable.Value && obj.ItemId == "430";
    }

    private static bool IsIndoorAnimalDrop(StardewValley.Object obj)
    {
        if (obj == null || obj.bigCraftable.Value)
            return false;
        // Never pick up Hay (178) on feeding troughs or placed furniture/machines
        if (obj.ItemId == "178")
            return false;
        if (obj.Category == StardewValley.Object.EggCategory || obj.Category == StardewValley.Object.MilkCategory)
            return true;
        return obj.ItemId is "440" or "444" or "446" or "107" or "289" or "928";
    }

    private static int CountEmptyTroughs(AnimalHouse house)
    {
        int count = 0;
        int mapW = house.map.Layers[0].LayerWidth;
        int mapH = house.map.Layers[0].LayerHeight;
        for (int x = 0; x < mapW; x++)
        {
            for (int y = 0; y < mapH; y++)
            {
                if (house.doesTileHaveProperty(x, y, "Trough", "Back") == null)
                    continue;
                if (!house.objects.ContainsKey(new Vector2(x, y)))
                    count++;
            }
        }
        return count;
    }
}
