using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;

public static class ValleyCaveChecks {
    public static void Run() {
        Test(CheckValleyTunnelsStayBehindTheCliffs);
        Test(CheckSurveyedRoutesStaySeparate);
        Test(CheckCaveForksHaveDistinctApproaches);
        Test(CheckX1ForkLetsThePlayerWalkIntoEachPassage);
        Test(CheckAllFiveSurfaceDensLeadToCrawlPassages);
        Test(CheckTheEntrancePassageStaysBentOverToTheCampfire);
        Test(CheckPlayerCanWalkIntoAndBackOutOfX1);
        Test(CheckTheCrumpledPageIsOnTheOpenApproachToX1);
        Test(CheckCaveLocationSurvivesSaveAndLoad);
        Test(CheckTheFirstTorchBurnRevealsTheLanternGoal);
        Test(CheckTheCampfireHasRoomToStandAndWalk);
        Test(CheckTheCampfireCanBeLitAfterTakingItsPage);
        Test(CheckFourKicksRepelARealCaveDenWolf);
        Test(CheckARecoveryBoxStaysWhereThePlayerDiedUnderground);
    }

    private static void CheckPlayerCanWalkIntoAndBackOutOfX1() {
        var world = new World(GameData.Create());
        var entrance = ValleyCaves.Entrance;
        world.Player = entrance + Terrain.Sideways * 1.3f;
        for (int i = 0; i < 44; i++) world.MovePlayer(-Terrain.Sideways * .12f);
        Require(world.CaveLocation is { } inside && ValleyCaves.Layout.Height(inside) == CaveHeight.BentOver
            && (world.Player - entrance).Dot(-Terrain.Sideways) > 3,
            "walking straight through X1 should carry the player beyond the surface cliff");
        for (int i = 0; i < 44; i++) world.MovePlayer(Terrain.Sideways * .12f);
        Require(world.CaveLocation == null && (world.Player - entrance).Dot(Terrain.Sideways) > .5f,
            "turning around and walking out of X1 should return the player to the valley");
    }

    private static void CheckTheCrumpledPageIsOnTheOpenApproachToX1() {
        var world = new World(GameData.Create());
        var markedSpot = new Vector2(14.50f, 28.26f);
        Require(ValleyCaves.Droppings.DistanceTo(markedSpot) < .10f && world.CanStandDry(markedSpot),
            "the pile should be on the marked patch of open ground beside X1");
        world.Player = markedSpot + Terrain.Sideways;
        world.UseCaveFind(World.CaveDroppings);
        Require(world.Me.DiaryFinding == DiaryFind.Droppings,
            "a player standing beside X1 should be able to pick up the crumpled page");
    }

    private static void CheckCaveLocationSurvivesSaveAndLoad() {
        var world = CaveValleySteps.Enter();
        var layout = ValleyCaves.Layout;
        var entry = world.CaveLocation ?? throw new InvalidOperationException("entering X1 should put the player in the surveyed cave");
        world.MovePlayer(layout.Direction(entry.Passage).Orthogonal() * .17f);
        var inside = world.CaveLocation;
        Require(inside is { Lateral: > .1f or < -.1f }, "the save should start off the passage centreline");
        var before = world.Player;
        var heading = world.CaveHeading;
        string save = world.Serialize();
        world.MovePlayer(layout.Direction(entry.Passage) * .4f);
        world.Deserialize(save);
        Require(world.CaveLocation == inside && world.Player.DistanceTo(before) < .001f && world.CaveHeading.Dot(heading) > .999f,
            "a load should restore where the player stood across the passage and which way they faced");
    }

    private static void CheckTheFirstTorchBurnRevealsTheLanternGoal() {
        var world = CaveValleySteps.Enter();
        var den = ValleyCaves.DenMouths[0].Inside;
        var layout = ValleyCaves.Layout;
        CaveValleySteps.PutInCave(world, layout.Towards(layout.AtNode(den), world.CaveLocation!.Value, 5.9f));
        SetupSteps.LightCaveTorch(world);
        Require(world.Goals.Status(GoalId.Lantern) == GoalStatus.Hidden, "the goal should stay hidden before taking a burn");
        world.Tick(1);
        Require(world.Health == 95 && world.Goals.Status(GoalId.Lantern) == GoalStatus.Active,
            "crawling with the torch should burn five health in one second and reveal the lantern goal");
        Require(world.CavePursuit is { Stage: CaveDenStage.Approach, WolfVisible: false },
            $"the den should growl without showing the wolf at {layout.Distance(world.CaveLocation!.Value, den):F2} m " +
            $"({world.CaveLocation}, stage {world.CavePursuit?.Stage})");
    }

    private static void CheckTheCampfireHasRoomToStandAndWalk() {
        var layout = ValleyCaves.Layout;
        var fire = layout.AtNode(ValleyCaves.Campfire);
        var origin = layout.Position(fire);
        foreach (var step in new Vector2[] { Terrain.Seaward * 3.4f, Terrain.Sideways * 3.4f, -Terrain.Sideways * 3.4f }) {
            var next = layout.Walk(fire, step);
            Require(layout.Contains(next) && layout.Height(next) == CaveHeight.FullHeight
                && ValleyCaves.Ground(layout.Position(next) - origin).DistanceTo(step) < .02f,
                "the player should be able to stand and walk across the campfire chamber");
        }
    }

    private static void CheckTheCampfireCanBeLitAfterTakingItsPage() {
        var world = CaveValleySteps.Enter();
        CaveValleySteps.PutInCave(world, ValleyCaves.Layout.AtNode(ValleyCaves.Campfire));
        world.UseCaveFind(World.CaveAshes);
        Require(!world.CaveFireLit && world.Me.DiaryFinding == DiaryFind.Ashes,
            "clicking the cold cave campfire should turn up the half-burned page first");
        world.Diary.Take();
        world.UseCaveFind(World.CaveAshes);
        Require(world.CaveFireLit, "feeding the cave campfire wood after taking the page should relight it");
    }

    private static void CheckFourKicksRepelARealCaveDenWolf() {
        var world = CaveValleySteps.Enter();
        var layout = ValleyCaves.Layout;
        int denNode = ValleyCaves.DenMouths[2].Inside;
        var start = layout.Towards(layout.AtNode(denNode), world.CaveLocation!.Value, 3.8f);
        CaveValleySteps.PutInCave(world, start);
        world.Tick(.05f);
        Require(world.CavePursuit is { Den: 2, Stage: CaveDenStage.Chase, WolfVisible: true },
            "crossing into chase range should spawn the wolf at its mapped den");
        for (int i = 0; i < 23; i++) world.Tick(.05f);
        for (int kick = 0; kick < 4; kick++) {
            world.KickCaveWolf();
            for (int frame = 0; frame < 12; frame++) world.Tick(.05f);
        }
        Require(world.CavePursuit is { Kicks: 4, Stage: CaveDenStage.Retreat or CaveDenStage.Home },
            "four landed kicks should interrupt the wolf and send it back home");
    }

    private static void CheckARecoveryBoxStaysWhereThePlayerDiedUnderground() {
        var world = CaveValleySteps.Enter();
        var fallen = world.CaveLocation;
        SetupSteps.InjurePlayer(world, 0);
        world.Tick(.1f);
        var graves = world.ThingsOf(ThingKind.Grave);
        Require(graves.Count == 1, "dying underground should leave a recovery box");
        var box = graves[0];
        Require(box.CaveGrave == fallen && box.Pos == world.Player, "the box has to stay where the player died");
        world.Tick(world.Data.RespawnSeconds + .1f, sleeping: true);
        Require(world.CaveLocation == null && !world.Reaches(box),
            "a player who respawned on the surface cannot loot the cave from there");
        CaveValleySteps.PutInCave(world, fallen!.Value);
        Require(world.Reaches(box), "after returning along the cave the player can reach the recovery box");
    }

    private static void CheckValleyTunnelsStayBehindTheCliffs() {
        var layout = ValleyCaves.Layout;
        Require(layout.Passages.Length > 0, "the valley map should have cave passages");
        for (int i = 0; i < layout.Passages.Length; i++) {
            if (i == ValleyCaves.EntryPassage) continue;
            var passage = layout.Passages[i];
            var a = layout.Nodes[passage.Start];
            var b = layout.Nodes[passage.End];
            for (int sample = 0; sample <= 12; sample++) {
                var at = a.Lerp(b, sample / 12f);
                Require(Terrain.FromMountains(new Vector2(at.X, at.Z)) < 0,
                    $"the tunnel at {at.X:0.0}, {at.Z:0.0} should stay behind the cliff wall");
            }
        }
    }

    private static void CheckSurveyedRoutesStaySeparate() {
        var layout = ValleyCaves.Layout;
        for (int i = 0; i < layout.Passages.Length; i++) {
            var first = layout.Passages[i];
            var a = ValleyCaves.Ground(layout.Nodes[first.Start]);
            var ab = ValleyCaves.Ground(layout.Nodes[first.End]) - a;
            for (int j = i + 1; j < layout.Passages.Length; j++) {
                var second = layout.Passages[j];
                if (first.Start == second.Start || first.Start == second.End
                    || first.End == second.Start || first.End == second.End) continue;
                var c = ValleyCaves.Ground(layout.Nodes[second.Start]);
                var cd = ValleyCaves.Ground(layout.Nodes[second.End]) - c;
                float cross = ab.Cross(cd);
                if (Mathf.Abs(cross) < .001f) continue;
                float alongFirst = (c - a).Cross(cd) / cross;
                float alongSecond = (c - a).Cross(ab) / cross;
                Require(alongFirst is < .001f or > .999f || alongSecond is < .001f or > .999f,
                    $"surveyed passages {i} and {j} should have rock between them at {a + ab * alongFirst}");
            }
        }
    }

    private static void CheckCaveForksHaveDistinctApproaches() {
        var layout = ValleyCaves.Layout;
        for (int node = 0; node < layout.Nodes.Length; node++) {
            var exits = new List<Vector2>(4);
            for (int i = 0; i < layout.Passages.Length; i++) {
                var passage = layout.Passages[i];
                if (passage.Start == node) exits.Add(layout.Direction(i));
                else if (passage.End == node) exits.Add(-layout.Direction(i));
            }
            if (exits.Count < 3) continue;
            for (int a = 0; a < exits.Count; a++)
                for (int b = a + 1; b < exits.Count; b++) {
                    float gap = Mathf.RadToDeg(Mathf.Abs(exits[a].AngleTo(exits[b])));
                    Require(gap >= 50, $"fork {node} should leave rock between distinct approaches (angle {gap:F1}°)");
                }
        }
    }

    private static void CheckX1ForkLetsThePlayerWalkIntoEachPassage() {
        var layout = ValleyCaves.Layout;
        int node = ValleyCaves.EntryMouth.Inside;
        var at = layout.AtNode(node);
        for (int i = 0; i < layout.Passages.Length; i++) {
            var passage = layout.Passages[i];
            if (passage.Start != node && passage.End != node) continue;
            var ahead = layout.Direction(i) * (passage.Start == node ? 1 : -1);
            var next = layout.Walk(at, ahead * 2.2f);
            Require(next is { Junction: null } && next.Passage == i,
                $"the central space at X1 should let the player steer into approach {i}");
        }
    }

    private static void CheckAllFiveSurfaceDensLeadToCrawlPassages() {
        var layout = ValleyCaves.Layout;
        var dens = ValleyCaves.DenMouths;
        Require(dens.Length == WolfPatrols.Dens.Length, "every existing wolf den should open onto the cave network");
        for (int i = 0; i < dens.Length; i++) {
            var den = dens[i];
            var inside = layout.Nodes[den.Inside];
            var ground = new Vector2(inside.X, inside.Z);
            Require(den.Surface == WolfPatrols.Dens[i].Mouth && Terrain.FromMountains(den.Surface) > 0 &&
                (ground - den.Surface).Dot(WolfPatrols.Dens[i].Face) < 0,
                $"den {i + 1} should keep its existing mouth and have the cave behind it");
            Require(float.IsFinite(layout.Distance(new CaveLocation(0, 0), den.Inside)),
                $"the entrance should have an underground route to den {i + 1}");
            foreach (var passage in layout.Passages)
                if (passage.Start == den.Inside || passage.End == den.Inside)
                    Require(passage.Height == CaveHeight.Crawling, $"every approach to den {i + 1} should require crawling");
        }
    }

    private static void CheckTheEntrancePassageStaysBentOverToTheCampfire() {
        var layout = ValleyCaves.Layout;
        int node = layout.Passages[ValleyCaves.EntryPassage].Start, campfire = ValleyCaves.Campfire;
        int legs = 0;
        foreach (var passage in layout.Passages) {
            if (passage.Height != CaveHeight.BentOver) continue;
            Require(passage.Start == node, "the bent-over passage should be continuous");
            node = passage.End;
            legs++;
        }
        Require(legs > 0 && node == campfire, "the bent-over passage should run all the way from X1 to the campfire");
    }
}
