using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;

internal static class BadlandsWildlifeChecks {
    public static void Run(GameData data) {
        Test(CheckDeerAndBoarsRoamOnDryGround, data);
        Test(CheckLoadingTheWorldRestoresWhereItsAnimalsWere, data);
        Test(CheckAnApproachedBoarChargesAndHurtsThePlayer, data);
        Test(CheckABoarHitLeavesThePlayerStumblingOrDownUntilTheyRecover, data);
        Test(CheckAFatalBoarChargeLeavesARecoveryBox, data);
        Test(CheckABoarTakesTwoOrThreeSolidShotgunHitsAndStaysDownAfterLoading, data);
        Test(CheckBoarsEatAcornsFromNaturalLeafSpots, data);
    }

    private static void CheckDeerAndBoarsRoamOnDryGround(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        bool deer = false, boar = false;
        for (int i = 0; i < BadlandsWildlife.Count; i++) {
            var animal = world.BadlandsAnimalAt(i);
            deer |= animal.Kind == WildlifeKind.Deer;
            boar |= animal.Kind == WildlifeKind.Boar;
        }
        Require(deer && boar, "the Badlands should have both deer and boars");
        for (int t = 0; t < 380; t++) {
            for (int i = 0; i < BadlandsWildlife.Count; i++) {
                var animal = world.BadlandsAnimalAt(i);
                Require(BadlandsTerrain.Open(animal.Position) && !BadlandsTerrain.InWater(animal.Position),
                    $"{animal.Kind} {i} left dry open ground at {animal.Position} on world time {world.Time}");
            }
            world.Tick(.5f);
        }
    }

    private static void CheckLoadingTheWorldRestoresWhereItsAnimalsWere(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        var deer = world.BadlandsAnimalAt(0);
        var boar = world.BadlandsAnimalAt(2);
        var saved = world.Serialize();
        world.Tick(3);
        Require(deer.Position.DistanceTo(world.BadlandsAnimalAt(0).Position) > 1, "deer should walk as time passes");
        Require(boar.Position.DistanceTo(world.BadlandsAnimalAt(2).Position) > 1, "boars should walk as time passes");
        world.Deserialize(saved);
        Require(world.BadlandsAnimalAt(0) == deer && world.BadlandsAnimalAt(2) == boar,
            "loading should restore the deer and boar to where they were at the saved time");
    }

    private static void CheckAnApproachedBoarChargesAndHurtsThePlayer(GameData data) {
        const int index = 2;
        var world = WorldSteps.EmptyWorld(data);
        world.Player = BadlandsSteps.DryApproach(world, index, 4);
        float health = world.Health;
        world.Tick(.05f);
        var waiting = world.BadlandsAnimalAt(index);
        Require(waiting.Mode == BoarMode.Bracing, "a nearby boar should turn and brace for its charge");
        for (int i = 0; i < 10; i++) world.Tick(.05f);
        Require(world.Health == health && world.BadlandsAnimalAt(index).Position == waiting.Position,
            "the boar should brace before moving or hurting the player");
        for (int i = 0; i < 26 && world.Health == health; i++) world.Tick(.05f);
        Require(world.Health < health && world.BadlandsAnimalAt(index).Position.DistanceTo(waiting.Position) > 2,
            "the boar should run the distance and hurt the player when it gets there");
    }

    private static void CheckABoarHitLeavesThePlayerStumblingOrDownUntilTheyRecover(GameData data) {
        foreach (float startingHealth in new[] { 84f, 83f }) {
            var world = WorldSteps.EmptyWorld(data);
            var start = BadlandsSteps.DryApproach(world, 2, 4);
            world.Player = start;
            SetupSteps.SetNeeds(world, health: startingHealth);
            for (int i = 0; i < 36 && world.Health == startingHealth; i++) world.Tick(.05f);
            bool falls = startingHealth == 83;
            float duration = falls ? 1.5f : .66f;
            var hit = world.Me.BoarHit;
            Require(world.Health == startingHealth - 34 && hit.HasValue && hit.Value.Knockdown == falls,
                "the charge should do 34 damage and knock the player down only below 50 health");
            world.MovePlayer(Vector2.Right * .2f);
            Require(world.Player == start, "input should not move the player while recovering from a charge");
            world.Tick(.3f);
            var pushed = world.Player;
            Require(pushed.DistanceTo(start) > .25f && world.CanStandDry(pushed), "the charge should push the player back on dry ground");
            var during = world.Me.BoarHit;
            world.Deserialize(world.Serialize());
            Require(world.Me.BoarHit == during && world.Player == pushed && world.Occupied, "a save should restore the ongoing reaction");
            world.Tick(duration - .35f);
            Require(world.Occupied, "the player should stay occupied until the reaction ends");
            world.Tick(.1f);
            Require(!world.Occupied && !world.Me.BoarHit.HasValue, "the player should recover when the reaction ends");
            pushed = world.Player;
            world.MovePlayer(Vector2.Right * .2f);
            Require(world.Player != pushed, "the player should be able to move on their own after recovering");
        }
    }

    private static void CheckAFatalBoarChargeLeavesARecoveryBox(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        world.Player = BadlandsSteps.DryApproach(world, 2, 4);
        SetupSteps.SetNeeds(world, health: 34);
        SetupSteps.Give(world, "berries", 2);
        for (int i = 0; i < 36 && !world.Dead; i++) world.Tick(.05f);
        Require(world.Dead && !world.Me.BoarHit.HasValue, "a fatal charge should start respawn without a stumble or knockdown");
        var body = world.ThingsOf(ThingKind.HumanCorpse).Single();
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.HumanCorpseId == body.Id && box.Inventory["berries"] == 2,
            "the fallen player should leave a body and a recovery box holding their belongings");
    }

    private static void CheckABoarTakesTwoOrThreeSolidShotgunHitsAndStaysDownAfterLoading(GameData data) {
        const int index = 2;
        var world = WorldSteps.EmptyWorld(data);
        world.Player = BadlandsSteps.DryApproach(world, index, 4);
        string gun = ShotgunSteps.Arm(world, spare: 2);
        var impacts = new List<CombatImpact>();
        world.CombatImpacted = impacts.Add;
        var shots = ShotgunSteps.WatchShots(world);
        var first = world.BadlandsAnimalAt(index);
        for (int shell = 1; shell <= 3; shell++) {
            var animal = world.BadlandsAnimalAt(index);
            var (way, pitch) = world.Shotguns.AimAt(animal.Position, world.WalkingHeight(animal.Position) + .56f);
            world.Shotguns.Shoot(way, pitch, gun);
            Require(shots.Count == shell && shots[^1].Pellets.Count(pellet => pellet.End == PelletEnd.Body) >= 7,
                $"shell {shell} should land solidly on the boar");
            Require(impacts.Count == shell && impacts[^1].Kind == CombatantKind.Boar && impacts[^1].Id == index,
                $"shell {shell} should hurt the boar in one blow");
            if (shell == 1) {
                Require(!impacts[^1].Fatal && world.BadlandsAnimalAt(index).Mode == BoarMode.Reeling,
                    "one solid shot should interrupt the boar without killing it");
                var wounded = world.BadlandsAnimalAt(index);
                float health = world.BadlandsBoars.Find(index)!.Health;
                var updated = new WorldUpdates().Capture(world);
                var entry = WorldUpdates.Read<BadlandsBoar>(updated[new EntryKey(EntryKey.Boar, index)]);
                Require(entry.Mode == BoarMode.Reeling && entry.Pos == wounded.Position && entry.Health == health,
                    "the update should carry the boar's reaction, position and remaining health");
                world.Deserialize(world.Serialize());
                Require(world.BadlandsAnimalAt(index) == wounded && world.BadlandsBoars.Find(index)?.Health == health,
                    "reloading should restore the wounded boar's pose, position and remaining health");
                world.Me.Selected = gun;
            }
            if (impacts[^1].Fatal) break;
            for (int i = 0; i < 6; i++) world.Tick(.1f);
            if (shell == 2) {
                world.Player = first.Position + (world.Player - first.Position).Normalized() * 8;
                for (int i = 0; i < 28; i++) world.Tick(.1f);
            }
        }
        var dead = world.BadlandsAnimalAt(index);
        Require(dead.Kind == WildlifeKind.Boar && dead.Mode == BoarMode.Dead && impacts[^1].Fatal,
            "two or three solid shells should bring the boar down");
        world.Deserialize(world.Serialize());
        world.Tick(10);
        Require(world.BadlandsAnimalAt(index) == dead, "a boar killed in the Badlands should stay down after a save is loaded");
    }

    private static void CheckBoarsEatAcornsFromNaturalLeafSpots(GameData data) {
        var world = new World(data);
        var spots = world.ThingsOf(ThingKind.LeafSpot).Where(spot => BadlandsTerrain.Contains(spot.Pos)).ToArray();
        int before = spots.Sum(LeafSpots.Acorns);
        for (int tick = 0; tick < 120 && spots.Sum(LeafSpots.Acorns) == before; tick++) world.Tick(.5f);
        Require(spots.Sum(LeafSpots.Acorns) < before, "a roaming boar should eat an acorn from a natural leaf spot");
        Require(spots.All(spot => spot.Remaining == World.LeavesPerSpot) && world.Backpack["acorn"] == 0,
            "the boar should eat only an acorn, leaving the leaves and giving the player nothing");
        var eaten = spots.First(spot => spot.Regrow > 0);
        int acorns = LeafSpots.Acorns(eaten);
        world.Deserialize(world.Serialize());
        Require(world.Find(eaten.Id) is { } loaded && loaded.Regrow == eaten.Regrow && LeafSpots.Acorns(loaded) == acorns,
            "loading should keep the acorn eaten and the ordinary acorn refill scheduled");
    }
}
