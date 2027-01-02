using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Sowing, watering, harvesting and clearing crops on a farm plot.</summary>
public sealed class Farms(World world) {
    public const float HalfSize = 3;
    public const int LitersPerDay = 10;
    public const int HealthyMinimum = LitersPerDay / 2, HealthyFull = LitersPerDay, WaterCapacity = 25;
    public const string OrganicWaste = "organic_waste";
    public const int WastePerCleanup = World.CompostBatch;
    internal const string WinterSowing = "Seeds and fertilizer wait until spring.";
    private const int CropSpotsPerSide = 4;
    internal const int CropSpotCount = CropSpotsPerSide * CropSpotsPerSide;
    internal const int RipeLook = 4, FirstRemainsLook = 5, UprootedLook = 7;
    internal const int CottonShoot = 8, CottonPlant = 9, RipeCotton = 10;
    private GameData Data => world.Data;
    private const int LightLitersPerHour = 1, HeavyLitersPerHour = 10;
    private const double WaterEpsilon = .0000001;
    private double WaterUse => LitersPerDay / (double)Data.DaySeconds;

    public CropDef Crop(Thing farm) => Data.Farm.Crops[farm.FarmCrop];

    /// <summary>A switch must leave the old crop's seed and harvest slots accessible until emptied.</summary>
    public string? CropBlock(Thing farm) {
        if (farm.FarmStage != FarmStage.Fallow) return "Finish harvesting or clearing this plot first.";
        var crop = Crop(farm);
        return farm.Inventory[crop.Seeds] > 0 || farm.Output![crop.Seeds] > 0 || farm.Output[crop.Item] > 0
            ? "Take out the seeds and harvested crop first." : null;
    }

    public void SetCrop(Thing farm, FarmCrop crop) {
        if (farm.Kind != ThingKind.Farm || world.Find(farm.Id) != farm || !Data.Farm.Crops.ContainsKey(crop)
            || farm.FarmCrop == crop || !world.Reaches(farm) || world.Busy()) return;
        if (CropBlock(farm) is string block) { world.Say(block); return; }
        if (world.Forwarded(Verb.SetFarmCrop, farm.Id, count: (int)crop)) return;
        farm.FarmCrop = crop;
    }

    public float GrowSeconds => Data.Farm.GrowDays * Data.DaySeconds;
    public float HarvestSeconds => Data.Farm.HarvestWorkdays * Data.WorkdaySeconds;

    public int WaterRoom(Thing farm) => Math.Max(0, HealthyFull - farm.Inventory[Water.Liquid] - (farm.FarmWaterFraction > 0 ? 1 : 0));

    public double WaterLevel(Thing farm) => farm.Inventory[Water.Liquid] + farm.FarmWaterFraction;
    public float Growth(Thing farm) => (float)(farm.Progress + farm.FarmGrowthFraction);
    public bool Dry(Thing farm) => WaterLevel(farm) == 0;
    public bool Soaked(Thing farm) => WaterLevel(farm) > HealthyFull;

    /// <summary>A plot's crop spots in a shuffled order that stays the same across saves.</summary>
    internal static int CropSpotInOrder(Thing farm, int order) {
        int start = (int)(Thing.Variation(farm.Id, 1) * CropSpotCount);
        int stride = 1 + 2 * (int)(Thing.Variation(farm.Id, 2) * (CropSpotCount / 2));
        return (start + order * stride) % CropSpotCount;
    }

    /// <summary>A crop spot inside the plot, offset from its centre in the plot's own direction.</summary>
    internal static Vector2 CropSpotOffset(Thing farm, int spot) {
        const float middle = (CropSpotsPerSide - 1) / 2f, spacing = 1.32f, jitter = .10f;
        return new Vector2((spot % CropSpotsPerSide - middle) * spacing + (Thing.Variation(farm.Id, 3 + 2 * spot) - .5f) * jitter,
            (spot / CropSpotsPerSide - middle) * spacing + (Thing.Variation(farm.Id, 4 + 2 * spot) - .5f) * jitter);
    }

    /// <summary>Spreads the workers assigned to this plot among its crop spots.</summary>
    internal Vector2? WorkerCropSpot(Thing farm, Worker worker) {
        int order = 0;
        foreach (var other in world.Workers)
            if (other.Id < worker.Id && World.HasDuty(other, farm.Id, JobKind.Farm)) order++;
        for (int i = 0; i < CropSpotCount; i++) {
            var spot = farm.ToWorld(CropSpotOffset(farm, CropSpotInOrder(farm, order + i)));
            if (world.CanStandDry(spot)) return spot;
        }
        return null;
    }

    /// <summary>Opens or closes the sprinkler inlet without changing the connected pipes.</summary>
    public void SetValve(Thing farm, bool closed) {
        if (farm.Kind != ThingKind.Farm || world.Find(farm.Id) != farm || !farm.PlumbingInstalled || !world.Reaches(farm) || world.Busy()) return;
        if (world.Forwarded(Verb.SetFarmValve, farm.Id, count: closed ? 1 : 0)) return;
        TurnValve(farm, closed);
    }

    internal bool ValveNeedsWork(Thing farm) => farm.PlumbingInstalled && (farm.FarmValveClosed
        ? WaterLevel(farm) < HealthyMinimum : WaterLevel(farm) >= HealthyFull);

    internal void TurnValve(Thing farm, bool closed) {
        if (farm.FarmValveClosed == closed) return;
        farm.FarmValveClosed = closed;
        if (closed) farm.ReceivingWater = false;
        world.Play("door_lock", farm.Pos);
    }

    public static bool Damaged(FarmStage stage) => stage is FarmStage.Dead or FarmStage.Spoiled or FarmStage.Uprooted;
    internal static bool HasStandingCrop(FarmStage stage) => stage is FarmStage.Growing or FarmStage.Ripe;

    /// <summary>Hoofprints from a raid remain on the plot through the following morning, even after cleanup.</summary>
    public bool HasHoofprints(Thing farm) => world.Time < farm.BoarHoofprintsUntil;

    /// <summary>Leaves a growing or ripe crop on the plot as remains. Only ripe crops can spoil.</summary>
    public bool Damage(Thing farm, FarmStage damage) {
        if (world.Remote || farm.Kind != ThingKind.Farm || world.Find(farm.Id) != farm || !Damaged(damage)
            || !HasStandingCrop(farm.FarmStage) || damage == FarmStage.Spoiled && farm.FarmStage != FarmStage.Ripe) return false;
        farm.FarmStage = damage;
        farm.Progress = 0;
        farm.FarmGrowthFraction = farm.FarmSoakedSeconds = 0;
        return true;
    }

    /// <summary>Leaves planted crops as remains when the world enters or loads in winter.</summary>
    internal void ApplySeason(Season season) {
        if (season != Season.Winter) return;
        foreach (var farm in world.ThingsOf(ThingKind.Farm)) Damage(farm, FarmStage.Dead);
    }

    /// <summary>What the plot shows, from bare soil through ripe crops and the three kinds of remains.</summary>
    public int CropLook(Thing farm) => farm.FarmStage switch {
        FarmStage.Ripe => farm.FarmCrop == FarmCrop.Cotton ? RipeCotton : RipeLook,
        FarmStage.Growing => (int)(Growth(farm) / GrowSeconds * 3) switch {
            0 => 1,
            1 => farm.FarmCrop == FarmCrop.Cotton ? CottonShoot : 2,
            _ => farm.FarmCrop == FarmCrop.Cotton ? CottonPlant : 3
        },
        FarmStage.Dead => FirstRemainsLook,
        FarmStage.Spoiled => FirstRemainsLook + 1,
        FarmStage.Uprooted => UprootedLook,
        _ => 0
    };

    internal void Tick(Thing farm, float dt) {
        if (farm.FarmStage == FarmStage.Fallow && world.Season != Season.Winter && farm.Inventory.Has(Crop(farm).Sow)) {
            farm.Inventory.Spend(Crop(farm).Sow);
            farm.FarmStage = FarmStage.Growing;
            farm.Progress = 0;
        }
        double rain = world.Weather.RainAt(farm) switch {
            Precipitation.Light => LightLitersPerHour / (double)Data.HourSeconds,
            Precipitation.Heavy => HeavyLitersPerHour / (double)Data.HourSeconds,
            _ => 0
        };
        double left = dt;
        if (farm.FarmStage == FarmStage.Growing) {
            double growth = farm.Progress + farm.FarmGrowthFraction, untilRipe = Math.Max(0, GrowSeconds - growth);
            double watered = rain >= WaterUse ? dt : (WaterLevel(farm) - HeldWater(farm)) / (WaterUse - rain);
            double grown = Math.Min(dt, Math.Min(untilRipe, watered));
            Moisten(farm, grown, rain, growing: true);
            left -= grown;
            if (farm.FarmStage == FarmStage.Growing) {
                // A reserve within rounding distance of empty still finishes the last fraction of growth.
                if (untilRipe - grown <= WaterEpsilon / WaterUse) { farm.FarmStage = FarmStage.Ripe; farm.Progress = 0; farm.FarmGrowthFraction = 0; } else {
                    growth += grown;
                    // Keep the subsecond part so small ticks do not round away growth near ripening.
                    farm.Progress = (float)Math.Floor(growth);
                    farm.FarmGrowthFraction = growth - farm.Progress;
                }
            }
        }
        Moisten(farm, left, rain, growing: false);
    }

    private void Moisten(Thing farm, double dt, double rain, bool growing) {
        if (dt <= 0) return;
        double water = WaterLevel(farm);
        double rate = rain - WaterUse;
        double next, soakedFor;
        if (water > HealthyFull) {
            soakedFor = rate < 0 ? Math.Min(dt, (water - HealthyFull) / -rate) : dt;
            next = water + dt * rate;
            if (!growing) {
                double floor = Math.Max(HealthyFull, HeldWater(farm));
                if (floor > HealthyFull) soakedFor = dt;
                next = Math.Max(floor, next);
            }
        } else {
            double belowFull = growing ? rate : rain;
            double untilFull = belowFull > 0 ? (HealthyFull - water) / belowFull : double.PositiveInfinity;
            soakedFor = Math.Max(0, dt - untilFull);
            next = soakedFor > 0 ? HealthyFull + soakedFor * rate : water + dt * belowFull;
        }
        if (farm.FarmStage is FarmStage.Growing or FarmStage.Ripe) {
            double soaked = farm.FarmSoakedSeconds + soakedFor;
            if (soaked >= Data.DaySeconds - WaterEpsilon) Damage(farm, farm.FarmStage == FarmStage.Ripe ? FarmStage.Spoiled : FarmStage.Dead);
            else farm.FarmSoakedSeconds = next > HealthyFull + WaterEpsilon ? soaked : 0;
        }
        SetWater(farm, next);
    }

    internal void Sprinkle(Thing farm, double liters) => SetWater(farm, WaterLevel(farm) + liters);

    internal void WaterWithdrawn(Thing farm) {
        if (!Soaked(farm)) farm.FarmSoakedSeconds = 0;
    }

    private static int HeldWater(Thing farm) => farm.Inventory.Holding ? farm.Inventory[Water.Liquid] - farm.Inventory.Free(Water.Liquid) : 0;

    private void SetWater(Thing farm, double liters) {
        liters = Math.Clamp(liters, 0, WaterCapacity);
        double nearest = Math.Round(liters);
        if (Math.Abs(liters - nearest) <= WaterEpsilon) liters = nearest;
        int whole = (int)liters, change = whole - farm.Inventory[Water.Liquid];
        if (change > 0) farm.Inventory.Add(Water.Liquid, change);
        else if (change < 0) farm.Inventory.Remove(Water.Liquid, -change);
        farm.FarmWaterFraction = liters - whole;
    }

    internal bool ValidWater(Thing farm) => farm.Inventory.Slots == Crop(farm).Sow.Count + 1 &&
        farm.FarmWaterFraction is >= 0 and < 1 && WaterLevel(farm) <= WaterCapacity &&
        farm.FarmGrowthFraction is >= 0 and < 1 && (farm.FarmStage == FarmStage.Growing || farm.FarmGrowthFraction == 0) &&
        farm.FarmSoakedSeconds >= 0 && farm.FarmSoakedSeconds < Data.DaySeconds &&
        (farm.FarmSoakedSeconds == 0 || Soaked(farm) && farm.FarmStage is FarmStage.Growing or FarmStage.Ripe);

    internal bool ValidStage(Thing farm) => Enum.IsDefined(farm.FarmStage) && Enum.IsDefined(farm.FarmCrop) &&
        (farm.BoarHoofprintsUntil == 0 ? farm.BoarHoofprintsFacing == 0 && farm.BoarHoofprintsSpot == null : float.IsFinite(farm.BoarHoofprintsUntil)
            && farm.BoarHoofprintsUntil > 0 && farm.Kind == ThingKind.Farm && farm.CaveFloor == null && BadlandsTerrain.Contains(farm.Pos)
            && farm.BoarHoofprintsFacing is >= -Mathf.Pi and <= Mathf.Pi && farm.BoarHoofprintsSpot is null or >= 0 and < CropSpotCount) &&
        (farm.Kind == ThingKind.Farm ? !Damaged(farm.FarmStage) || farm.Progress >= 0 && farm.Progress <= HarvestSeconds
        : farm.FarmCrop == FarmCrop.Wheat && farm.FarmStage == FarmStage.Fallow && farm.FarmWaterFraction == 0 && farm.FarmGrowthFraction == 0 && farm.FarmSoakedSeconds == 0 && !farm.FarmValveClosed);

    /// <summary>
    /// Adds harvest work, from the player or any number of workers, to the plot's one shared progress.
    /// A finished harvest waits at full progress until the plot has room for the yield, so nothing is lost.
    /// </summary>
    internal void Harvest(Thing farm, float dt) {
        if (farm.FarmStage != FarmStage.Ripe) return;
        farm.Progress = Math.Min(HarvestSeconds, farm.Progress + dt);
        if (farm.Progress < HarvestSeconds) return;
        if (!YieldFits(farm)) return;
        var yield = farm.Output ?? farm.Inventory;
        foreach (var (item, amount) in Crop(farm).Yield) { yield.Add(item, amount); world.Got(item); }
        farm.FarmStage = FarmStage.Fallow; farm.Progress = 0; farm.FarmSoakedSeconds = 0; farm.Rounds++;
    }

    /// <summary>Clears a ripe crop that was eaten in the field, preserving what is already in the plot's slots.</summary>
    internal bool EatRipeCrop(Thing farm) {
        if (farm.FarmStage != FarmStage.Ripe) return false;
        farm.FarmStage = FarmStage.Fallow;
        farm.Progress = 0;
        farm.FarmSoakedSeconds = 0;
        return true;
    }

    /// <summary>Clears a damaged plot once the crew's shared work is done and all the Organic waste fits.</summary>
    internal void Clear(Thing farm, float dt) {
        if (!Damaged(farm.FarmStage)) return;
        farm.Progress = Math.Min(HarvestSeconds, farm.Progress + dt);
        if (farm.Progress < HarvestSeconds || !WasteFits(farm)) return;
        farm.Output!.Add(OrganicWaste, WastePerCleanup);
        world.Got(OrganicWaste);
        farm.FarmStage = FarmStage.Fallow;
        farm.Progress = 0;
    }

    internal static bool WasteFits(Thing farm) => farm.Output!.Room(OrganicWaste) >= WastePerCleanup;

    /// <summary>How many more of an item a plot's input slots take: what one sowing still lacks.</summary>
    internal int SowRoom(Thing farm, string item) => Crop(farm).Sow.TryGetValue(item, out int sowing) ? Math.Max(0, sowing - farm.Inventory[item]) : 0;

    /// <summary>Whether a plot has room for a whole harvest.</summary>
    internal bool YieldFits(Thing farm) => (farm.Output ?? farm.Inventory).Fits(Crop(farm).Yield);
}
