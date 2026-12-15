using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Sowing, watering, harvesting and clearing wheat on a farm plot.</summary>
public sealed class Farms(World world) {
    public const float HalfSize = 3;
    public const int LitersPerDay = 10;
    public const string OrganicWaste = "organic_waste";
    public const int WastePerCleanup = World.CompostBatch;
    internal const int RipeLook = 4, FirstRemainsLook = 5, UprootedLook = 7;
    private GameData Data => world.Data;
    private float SecondsPerLiter => Data.DaySeconds / LitersPerDay;

    public string Crop => crop ??= Data.Farm.Yield.Keys.First();
    private string? crop;
    public float GrowSeconds => Data.Farm.GrowDays * Data.DaySeconds;
    public float HarvestSeconds => Data.Farm.HarvestWorkdays * Data.WorkdaySeconds;

    public int WaterRoom(Thing farm) =>
        Math.Max(0, LitersPerDay - farm.Inventory[Water.Liquid] - (farm.FarmWaterLeft > 0 ? 1 : 0));

    public float WaterLevel(Thing farm) => farm.Inventory[Water.Liquid] + farm.FarmWaterLeft / SecondsPerLiter;
    public float Growth(Thing farm) => farm.Progress + (farm.FarmWaterLeft > 0 ? SecondsPerLiter - farm.FarmWaterLeft : 0);
    public bool Dry(Thing farm) => farm.FarmWaterLeft == 0 && farm.Inventory[Water.Liquid] == 0;

    public static bool Damaged(FarmStage stage) => stage is FarmStage.Dead or FarmStage.Spoiled or FarmStage.Uprooted;
    internal static bool HasStandingCrop(FarmStage stage) => stage is FarmStage.Growing or FarmStage.Ripe;

    /// <summary>Hoofprints from a raid remain on the plot through the following morning, even after cleanup.</summary>
    public bool HasHoofprints(Thing farm) => world.Time < farm.BoarHoofprintsUntil;

    /// <summary>Leaves a growing or ripe crop on the plot as remains. Only ripe wheat can spoil.</summary>
    public bool Damage(Thing farm, FarmStage damage) {
        if (world.Remote || farm.Kind != ThingKind.Farm || world.Find(farm.Id) != farm || !Damaged(damage)
            || !HasStandingCrop(farm.FarmStage) || damage == FarmStage.Spoiled && farm.FarmStage != FarmStage.Ripe) return false;
        farm.FarmStage = damage;
        farm.Progress = 0;
        return true;
    }

    /// <summary>What the plot shows, from bare soil through ripe wheat and the three kinds of remains.</summary>
    public int CropLook(Thing farm) => farm.FarmStage switch {
        FarmStage.Ripe => RipeLook,
        FarmStage.Growing => 1 + Math.Min(2, (int)(Growth(farm) / GrowSeconds * 3)),
        FarmStage.Dead => FirstRemainsLook,
        FarmStage.Spoiled => FirstRemainsLook + 1,
        FarmStage.Uprooted => UprootedLook,
        _ => 0
    };

    internal void Tick(Thing farm, float dt) {
        if (farm.FarmStage == FarmStage.Fallow && farm.Inventory.Has(Data.Farm.Sow)) {
            farm.Inventory.Spend(Data.Farm.Sow);
            farm.FarmStage = FarmStage.Growing;
            farm.Progress = farm.FarmWaterLeft > 0 ? farm.FarmWaterLeft - SecondsPerLiter : 0;
        }
        if (farm.FarmStage != FarmStage.Growing) return;
        while (dt > 0) {
            float untilRipe = GrowSeconds - farm.Progress;
            // Subtract the whole liter first so a nearly ripe crop never rounds up to needing one more.
            if (farm.FarmWaterLeft > 0) untilRipe = untilRipe - SecondsPerLiter + farm.FarmWaterLeft;
            else if (untilRipe > 0) {
                if (farm.Inventory.Remove(Water.Liquid, 1) == 0) return;
                farm.FarmWaterLeft = SecondsPerLiter;
            }
            float grown = Math.Clamp(untilRipe, 0, Math.Min(dt, farm.FarmWaterLeft));
            farm.FarmWaterLeft -= grown;
            if (grown >= untilRipe) { farm.FarmStage = FarmStage.Ripe; farm.Progress = 0; return; }
            // Add one complete liter at a time so rounding each tick cannot shorten a day's growth.
            if (farm.FarmWaterLeft == 0) farm.Progress += SecondsPerLiter;
            dt -= grown;
        }
    }

    internal bool ValidWater(Thing farm) => farm.Inventory.Slots == Data.Farm.Sow.Count + 1 &&
        farm.FarmWaterLeft >= 0 && farm.FarmWaterLeft <= SecondsPerLiter &&
        farm.Inventory[Water.Liquid] + (farm.FarmWaterLeft > 0 ? 1 : 0) <= LitersPerDay;

    internal bool ValidStage(Thing farm) => Enum.IsDefined(farm.FarmStage) &&
        (farm.BoarHoofprintsUntil == 0 ? farm.BoarHoofprintsFacing == 0 : float.IsFinite(farm.BoarHoofprintsUntil)
            && farm.BoarHoofprintsUntil > 0 && farm.Kind == ThingKind.Farm && farm.CaveFloor == null && BadlandsTerrain.Contains(farm.Pos)
            && farm.BoarHoofprintsFacing is >= -Mathf.Pi and <= Mathf.Pi) &&
        (farm.Kind == ThingKind.Farm ? !Damaged(farm.FarmStage) || farm.Progress >= 0 && farm.Progress <= HarvestSeconds : farm.FarmStage == FarmStage.Fallow);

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
        foreach (var (item, amount) in Data.Farm.Yield) { yield.Add(item, amount); world.Got(item); }
        farm.FarmStage = FarmStage.Fallow; farm.Progress = 0; farm.Rounds++;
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
    internal int SowRoom(Thing farm, string item) => Data.Farm.Sow.TryGetValue(item, out int sowing) ? Math.Max(0, sowing - farm.Inventory[item]) : 0;

    /// <summary>Whether a plot has room for a whole harvest.</summary>
    internal bool YieldFits(Thing farm) => (farm.Output ?? farm.Inventory).Fits(Data.Farm.Yield);
}
