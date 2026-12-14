using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Explored survey zones and a sample quote for an isolated review, with optional staged publication.</summary>
internal partial class GeologicalSurveyReview : Node {
    internal const int SamplePrice = 100;
    internal const float VisitDaySeconds = 120;
    internal static readonly GeologicalSurveySurcharge SampleSurcharge = new(25, 2);
    private static readonly Vector2[] WolfApproaches = [new(4, -4), new(-4, -4), new(6, 0), new(0, 6)];
    internal static Cliff InlandIronCliff => Array.Find(Cliff.All, cliff => cliff.Ore == ThingKind.Iron && cliff.DeepOre == ThingKind.Coal);
    internal static bool IsVisit(string? scene) => scene is "cabin" or "tent" or "danger";
    private World world = null!;

    internal static void Stage(World world, WorldView view, string scene) {
        world.Player = BadlandsTerrain.Point(9, 35);
        world.Look();
        world.Construction.Build(ThingKind.Chest, BadlandsTerrain.Point(10, 33).Round());
        foreach (var cliff in Cliff.All) {
            world.Player = cliff.MineSpot + cliff.Face * 5;
            world.Look();
        }
        var iron = InlandIronCliff;
        world.Player = iron.MineSpot + iron.Face * 5;
        world.S.Backpack.Add(Inventory.Coins, SamplePrice * 2);
        if (scene == "report") {
            if (!world.GeologicalSurveys.Order(world.Player, SamplePrice)) throw new InvalidOperationException("Could not order the review survey.");
            for (int dawn = 1; dawn <= 2; dawn++) {
                world.S.Time = world.Data.DaySeconds * dawn - .25f;
                world.Tick(.25f, sleeping: true);
            }
            if (world.GeologicalSurveys.Pending != null) throw new InvalidOperationException("Could not stage the geological survey report.");
        }
        if (!IsVisit(scene)) return;
        world.Player = Terrain.Spawn;
        world.Look();
        world.S.Time = world.Data.DaySeconds * .84f;
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.Add(ThingKind.Hut, Terrain.Spawn + new Vector2(-3, 3));
        if (scene == "tent") {
            var fire = world.Add(ThingKind.Campfire, Terrain.Spawn + new Vector2(1, -2));
            fire.Inventory.Add("wood", 6);
            world.S.Backpack.Add("wood", 2);
        }
        if (scene is "tent" or "danger") view.AddChild(new GeologicalSurveyReview { world = world });
    }

    public override void _Process(double delta) {
        if (!world.Dusk || world.DayPhase >= world.Data.WolfRetreatStarts || world.GeologicalSurveys.Outside is not Worker geologist) return;
        // A single wolf comes from just beyond the campsite. Its hunt and the fire use normal simulation rules.
        foreach (var offset in WolfApproaches) {
            var at = geologist.Pos + offset;
            if (!world.CanStandDry(at) || world.Protected(at)) continue;
            world.S.Wolves.Add(new Wolf { Pos = at, Health = world.Data.WolfHealth, Heading = (-offset).Angle() });
            QueueFree();
            return;
        }
    }
}
