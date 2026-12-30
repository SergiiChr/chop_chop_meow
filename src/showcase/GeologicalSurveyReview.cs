using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Explored survey zones, coins, and optional visit scenarios for an isolated review.</summary>
internal partial class GeologicalSurveyReview : Node {
    internal static bool Active => Launch.Has("--showcase") && Launch.Has("--geological-survey");
    internal const float VisitDaySeconds = 120;
    internal static readonly GeologicalSurveySurcharge SampleSurcharge = new(25, 2);
    private static readonly Vector2[] WolfApproaches = [new(4, -4), new(-4, -4), new(6, 0), new(0, 6)];
    internal static Cliff InlandIronCliff => Array.Find(Cliff.All, cliff => cliff.Ore == ThingKind.Iron && cliff.DeepOre == ThingKind.Coal);
    internal static bool IsVisit(string? scene) => scene is "cabin" or "tent" or "danger";
    private World world = null!;
    private WorldView? chase;
    private float approach = 1;

    internal static void Stage(World world, WorldView view, string scene) {
        var badlands = BadlandsTerrain.Point(9, 35);
        world.Player = badlands;
        world.Look();
        world.Construction.Build(ThingKind.Chest, BadlandsTerrain.Point(10, 33).Round());
        foreach (var cliff in Cliff.All) {
            world.Player = cliff.MineSpot + cliff.Face * 5;
            world.Look();
        }
        var iron = InlandIronCliff;
        world.Player = iron.MineSpot + iron.Face * 5;
        int fee = world.GeologicalSurveys.Price;
        var post = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(2, 2));
        post.Wages!.Add(Inventory.Coins, 60);
        world.S.Backpack.Add(Inventory.Coins, IsVisit(scene) ? fee * 2 : LandClaims.At(badlands)!.Price + fee);
        if (scene is "report" or "geologist") {
            if (!world.GeologicalSurveys.Order(world.Player, fee)) throw new InvalidOperationException("Could not order the review survey.");
            world.S.Time = world.Data.DaySeconds - .25f;
            world.Tick(.25f, sleeping: true);
            if (scene == "geologist") {
                // Keep the low camera angles clear of the trees between the lens and the tent.
                var at = world.GeologicalSurveys.Outside!.Pos;
                bool wolves = Launch.Has("--wolf-chase");
                world.S.Things.RemoveAll(ThingKind.Tree, tree => tree.Pos.DistanceTo(at) < (wolves ? 75 : 24));
                world.Player = Terrain.Spawn;
                world.Look();
                world.S.Time = world.Data.DaySeconds * (1 + Launch.Number("--day-phase", wolves ? world.Data.DuskStarts : .25f));
                if (wolves) {
                    view.LitAt = world.Data.DaySeconds * .35f;
                    world.WolfPatrols.KeepDensShut();
                    view.AddChild(new GeologicalSurveyReview { world = world, chase = view });
                }
                world.Tick(0);
                view.CameraOn = at;
                view.ReviewPlayerHidden = true;
                view.ReviewCameraLift = .85f;
                view.Zoom = Launch.Number("--zoom", wolves ? 3.65f : 4);
                view.CameraPitch = Launch.Number("--camera-pitch", wolves ? 29 : 22);
                view.CameraTurn = Launch.Number("--camera-turn", wolves ? -45 : -72);
                return;
            }
            world.S.Time = world.Data.DaySeconds * 2 - .25f;
            world.Tick(.25f, sleeping: true);
            if (world.GeologicalSurveys.Pending != null) throw new InvalidOperationException("Could not stage the geological survey report.");
        }
        if (!IsVisit(scene)) { world.Player = badlands; return; }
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
        if (chase != null) {
            if (world.GeologicalSurveys.Outside is not Worker visitor) return;
            world.Player = visitor.Pos;
            chase.CameraOn = visitor.Pos;
            if (approach <= 0) return;
            approach -= (float)delta;
            if (approach > 0) return;
            // The hidden observer stays beside the geologist so the whole chase remains visible.
            foreach (var offset in new[] { new Vector2(-4.5f, 0), new Vector2(-6, 1.6f) }) {
                var wolf = new Wolf { Pos = visitor.Pos + offset, Heading = (-offset).Angle(), Health = world.Data.WolfHealth };
                wolf.Shunned.Add(world.Me.Id);
                world.S.Wolves.Add(wolf);
            }
            return;
        }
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
