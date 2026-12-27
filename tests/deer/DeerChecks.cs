using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static DeerSteps;
using static ExplosiveSteps;
using static SetupSteps;
using static WorldSteps;

public static class DeerChecks {
    public static void Run(GameData data) {
        Test(CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall, data);
        Test(CheckDeerWalkFromTheMountainsToBushesNearCamp, data);
        Test(CheckDeerCanStillReachTheValleyWhenACabinBlocksTheirLanding, data);
        Test(CheckBrowsingTakesOnlyLocalBerriesAndHoofprintsLastThroughMorning, data);
        Test(CheckABrowsingDeerKeepsItsIdentityAfterLoading, data);
        Test(CheckThePlayerCanShootADeerAndSaveItsBody, data);
        Test(CheckALoneDeerRunsFasterThanASprintingPlayer, data);
        Test(CheckAPlayerBelowTheCliffDoesNotStartleADeerAboveThem, data);
        Test(CheckANearbyDeerTurnsFlightIntoAKick, data);
        Test(CheckWildVisitorsCanComeCloseEnoughToStandTogether, data);
        Test(CheckThePlayerCanDodgeAStagsWarnedCharge, data);
        Test(CheckAStagsChargeHitsOnce, data);
        Test(CheckAStagImpalesAPlayerWithFiftyHealth, data);
        Test(CheckTheImpaledBodyFollowsTheTineUntilRelease);
        Test(CheckAnAxeCanInterruptAStagsChargeWarning, data);
        Test(CheckAFleeingDeerAllocatesNothing, data);
    }

    private static void CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        // By 01:50 all five dens are due to send their first wolf and the extra departures have yet to begin.
        RunUntilPhase(world, (19 + 50f / 60) / 24);
        SafeTick(world, .1f);
        int visiting = world.Deer.Herd.Count(deer => deer.Activity != DeerActivity.Downed);
        Require(world.Wolves.Count == 5 && visiting is 1 or 2,
            $"with five wolves out, one or two live deer should visit. Wolves {world.Wolves.Count}, live deer {visiting}.");

        // Start with clear routes to observe the effect of fewer wolves after the first patrol may have left a carcass.
        world = EmptyWorld(data);
        // Bring down four dens using the same charges that permanently reduce the valley's wolf population in play.
        for (int i = 0; i < 4; i++) {
            var den = WolfPatrols.Dens[i];
            SetOff(world, PutDownCharge(world, den.Door), den.Door + den.Face * 12);
        }
        world.Player = Terrain.Point(125, 0);
        var reachedValley = new HashSet<int>();
        (int Id, float Arrived)[] staying = [];
        // Observe fresh daytime visits. Later the remaining den sends out its pack.
        SafeTick(world, 210, until: () => {
            ObserveTravel();
            staying = world.Deer.Herd.Where(d => d.Activity == DeerActivity.Foraging && world.Time - d.Arrived < 75)
                .Select(d => (d.Id, d.Arrived)).ToArray();
            return staying.Length > 2;
        });
        Require(staying.Length > 2, $"more than two recent visitors should reach the valley together, found {staying.Length}");
        SafeTick(world, 60, until: () => {
            ObserveTravel();
            return false;
        });
        int remained = staying.Count(visit => world.Deer.Find(visit.Id) is { Activity: DeerActivity.Foraging } deer && deer.Arrived == visit.Arrived);
        Require(remained > 2,
            $"more than two of the same deer should stay after wolves fall, found {remained} of {staying.Length} after an hour and a half");
        Require(reachedValley.Count == DeerHabitat.RouteCount,
            $"every route should reach the valley in low wolf pressure, found {reachedValley.Count} of {DeerHabitat.RouteCount}");
        RunUntilPhase(world, world.WolfPatrols.OpeningPhase);
        SafeTick(world, 12);
        Require(world.Wolves.Count == 1, $"one den should send out a wolf, found {world.Wolves.Count}");

        void ObserveTravel() {
            foreach (var deer in world.Deer.Herd) {
                Require(!World.InOutcrop(deer.Pos), $"deer {deer.Id} should walk clear of outcrops at {deer.Pos}");
                if (deer.Activity == DeerActivity.Foraging) reachedValley.Add(deer.Id);
            }
        }
    }

    private static void CheckDeerWalkFromTheMountainsToBushesNearCamp(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        world.Tick(.25f);
        var visitor = world.Deer.Herd.Single();
        int id = visitor.Id;
        var refuge = visitor.Pos;
        Require(Terrain.FromMountains(refuge) < -5 && !world.CanStand(refuge),
            $"the deer should start partway up the mountain, where the player cannot go, found {refuge}");
        var before = refuge;
        float refugeHeight = ValleyGround.CliffHeight(refuge), lowerLedge = refugeHeight, steepest = 0, ledgeDistance = 0;
        SafeTick(world, 75, until: () => {
            float span = before.DistanceTo(visitor.Pos);
            if (span > .01f) {
                float height = ValleyGround.CliffHeight(visitor.Pos);
                float grade = Math.Abs(height - ValleyGround.CliffHeight(before)) / span;
                steepest = Math.Max(steepest, grade);
                if (Terrain.FromMountains(visitor.Pos) < -6) {
                    lowerLedge = Math.Min(lowerLedge, height);
                    ledgeDistance += Math.Abs(Terrain.Along(visitor.Pos) - Terrain.Along(before));
                }
            }
            before = visitor.Pos;
            return visitor.Activity == DeerActivity.Browsing;
        });
        Require(visitor.Activity == DeerActivity.Browsing && visitor.Bush == bush.Id && world.CanStand(visitor.Pos),
            $"the same deer {id} should reach the bush on the valley floor, found {visitor.Pos} ({visitor.Activity})");
        Require(refugeHeight > 3 && steepest < .9f,
            $"the route should descend from several metres up at a walking grade, found {refugeHeight:F2} m and {steepest:F2} rise per metre");
        Require(ledgeDistance > 5, $"the deer should follow a ledge across the mountain face for several metres, found {ledgeDistance:F2} m");
        Require(refugeHeight - lowerLedge > 3.5f,
            $"the rock steps between the lower ledge and the refuge should rise several metres, found {refugeHeight - lowerLedge:F2} m");
        Require(visitor.Distance > refuge.DistanceTo(visitor.Pos) - .01, "The deer should cover the route on foot.");
    }

    private static void CheckDeerCanStillReachTheValleyWhenACabinBlocksTheirLanding(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        world.Tick(.25f);
        var visitor = world.Deer.Herd.Single();
        world.Add(ThingKind.Hut, Terrain.Point(192, -28.5f));
        SafeTick(world, 75, until: () => visitor.Activity == DeerActivity.Browsing);
        Require(visitor.Activity == DeerActivity.Browsing && visitor.Bush == bush.Id,
            $"the deer should come around a cabin built where its route reaches the valley, found {visitor.Pos} ({visitor.Activity})");
    }

    private static void CheckBrowsingTakesOnlyLocalBerriesAndHoofprintsLastThroughMorning(GameData data) {
        var world = EmptyWorld(data);
        var near = PutBushInDeerHabitat(world);
        var far = world.Add(ThingKind.Berries, Terrain.Point(203, 0), World.BushBerries);
        var trail = UntilHoofprints(world, near);
        Require(near.Remaining == World.BushBerries - 3 && far.Remaining == World.BushBerries &&
            trail.Pos.DistanceTo(near.Pos) <= 1.25f,
            "The visitor should take three berries locally and leave hoofprints within reach of the browsed bush.");
        // Take away the berries so the next hoofprints would have to come from another bush.
        near.Remaining = far.Remaining = 0;
        near.Regrow = far.Regrow = world.Time + 3 * data.DaySeconds;
        RunUntil(world, data.DaySeconds + data.HourSeconds * 6 - 1);
        Require(world.Deer.Hoofprints.Contains(trail), "the same hoofprints should be visible late the next morning");
        RunUntil(world, data.DaySeconds + data.HourSeconds * 6 + 1);
        Require(!world.Deer.Hoofprints.Contains(trail), "the previous day's hoofprints should wear away at noon");
    }

    private static void CheckABrowsingDeerKeepsItsIdentityAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        SafeTick(world, 75, until: () => world.Deer.Herd.Any(d => d.Activity == DeerActivity.Browsing));
        var deer = world.Deer.Herd.Single(d => d.Bush == bush.Id);
        string saved = world.Serialize();
        var (id, pos, distance) = (deer.Id, deer.Pos, deer.Distance);
        var marks = UntilHoofprints(world, bush);
        world.Deserialize(saved);
        Require(world.Deer.Find(id) is ValleyDeer restored && restored.Bush == bush.Id &&
            restored.Pos == pos && restored.Distance == distance && restored.Activity == DeerActivity.Browsing &&
            world.Deer.Hoofprints.Count == 0, "loading should restore the same deer partway through browsing");
        UntilHoofprints(world, world.Find(bush.Id)!);
        Require(world.Deer.Hoofprints.Single() == marks, "the restored deer should leave the same hoofprints when it finishes");
        string withHoofprints = world.Serialize();
        world.Tick(data.DaySeconds * 2);
        world.Deserialize(withHoofprints);
        Require(world.Deer.Hoofprints.Single() == marks, "hoofprints should survive save and load");
    }

    private static void CheckThePlayerCanShootADeerAndSaveItsBody(GameData data) {
        var world = EmptyWorld(data);
        PutBushInDeerHabitat(world);
        SafeTick(world, 75, until: () => world.Deer.Herd.Any(d => d.Activity == DeerActivity.Browsing));
        var deer = world.Deer.Herd.First(d => d.Activity == DeerActivity.Browsing);
        world.Player = deer.Pos + Terrain.Seaward * 4;
        var gun = ShotgunSteps.Arm(world);
        var (way, pitch) = world.Shotguns.AimAt(deer.Pos, world.WalkingHeight(deer.Pos) + .87f);
        world.Shotguns.Shoot(way, pitch, gun);
        Require(deer.Activity == DeerActivity.Downed, "a close shot through a deer should leave a body");
        string saved = world.Serialize();
        world.NewGame();
        world.Deserialize(saved);
        Require(world.Deer.Find(deer.Id) is { Activity: DeerActivity.Downed } body && body.Pos == deer.Pos,
            "loading should restore the downed deer with the same identity and position");
    }

    private static void CheckALoneDeerRunsFasterThanASprintingPlayer(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Point(105, 0);
        var (stag, _) = DeerOnOpenGround(world, at, 18);
        world.Player = at - Vector2.Right * 3;
        world.Me.Sprinting = true;
        float pace = world.PlayerSpeed;
        for (int step = 0; step < 30; step++) {
            world.MovePlayer(Vector2.Right * (pace / 60), 1f / 60);
            world.Tick(1f / 60);
        }
        Require(stag.Activity == DeerActivity.Fleeing && stag.Pos.DistanceTo(world.Player) > 3.4f,
            "a lone deer should open a gap against a player sprinting straight after it");
    }

    private static void CheckAPlayerBelowTheCliffDoesNotStartleADeerAboveThem(GameData data) {
        var world = EmptyWorld(data);
        float edge = Terrain.HalfWidth(105, 1);
        var above = Terrain.Point(105, edge + 2);
        var (stag, _) = DeerOnOpenGround(world, above, 18);
        world.Player = Terrain.Point(105, edge - .6f);
        Require(world.CanStand(world.Player) && ValleyGround.CliffHeight(above) > 2,
            "the player should be at the foot of the slope, well below the deer");
        SafeTick(world, .25f);
        Require(stag.Pos == above && stag.Activity == DeerActivity.Foraging,
            "a deer high on the slope should stay where it is when the player walks below it");
    }

    private static void CheckANearbyDeerTurnsFlightIntoAKick(GameData data) {
        var world = EmptyWorld(data);
        var (stag, doe) = DeerOnOpenGround(world, Terrain.Point(105, 0), 5);
        world.Player = doe.Pos - Vector2.Right * .84f;
        Require(world.Deer.Inspect(doe).Contains("High") && world.Deer.Inspect(doe).Contains("nearby"),
            "a close herd mate should raise the displayed Aggression and explain it");
        float healthy = world.Health;
        SafeTick(world, .33f);
        Require(doe.Activity == DeerActivity.Kick && world.Health == healthy, "the doe should rear before the kick lands");
        SafeTick(world, .55f);
        Require(world.Health < healthy && stag.Activity != DeerActivity.Charging, "the hoof strike should hurt the player once it reaches them");
    }

    private static void CheckWildVisitorsCanComeCloseEnoughToStandTogether(GameData data) {
        var world = EmptyWorld(data);
        var den = WolfPatrols.Dens[0];
        SetOff(world, PutDownCharge(world, den.Door), den.Door + den.Face * 12);
        world.Player = Terrain.Point(125, 0);
        world.Add(ThingKind.Berries, Terrain.Point(155, -27), World.BushBerries);
        world.Add(ThingKind.Berries, Terrain.Point(157, -31), World.BushBerries);
        SafeTick(world, 135, until: () => world.Deer.Herd.Count(d => world.Deer.Inspect(d).Contains("High")) >= 2);
        Require(world.Deer.Herd.Count(d => world.Deer.Inspect(d).Contains("High")) >= 2,
            "deer walking in from the mountains should be able to meet near two planted bushes");
    }

    private static void CheckThePlayerCanDodgeAStagsWarnedCharge(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        var warningAt = stag.Pos;
        world.Player = stag.Pos - Vector2.Right * 4;
        float healthy = world.Health;
        SafeTick(world, .6f);
        Require(stag.Activity == DeerActivity.ChargeWarning && world.Health == healthy && stag.Pos == warningAt &&
            Vector2.FromAngle(stag.Heading).Dot(Vector2.Left) > .99f, "the stag should face the player and warn before moving or doing damage");
        world.Player += Vector2.Down * 1.8f;
        SafeTick(world, .9f);
        Require(world.Health == healthy && stag.Pos.X < Terrain.Point(105, 0).X - 3,
            "the stag should go through its original line and miss a player who stepped sideways");
    }

    private static void CheckAStagsChargeHitsOnce(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 4;
        SetNeeds(world, health: 51);
        float healthy = world.Health;
        SafeTick(world, 2, step: 1f / 60, until: () => world.Health < healthy);
        float hit = world.Health;
        Require(hit == 15 && !world.Dead && stag.Activity == DeerActivity.Recovering,
            $"a player hit above the impale threshold should survive the ordinary charge with 15 health, found {hit} and {stag.Activity}");
        SafeTick(world, .66f);
        Require(world.Health == hit, "the same charge should only hurt the player once");
    }

    private static void CheckAStagImpalesAPlayerWithFiftyHealth(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 4;
        SetNeeds(world, health: 50);
        Give(world, "wood", 1);
        SafeTick(world, 2, step: 1f / 60, until: () => world.Dead);
        Require(world.Dead && world.Health == 0 && stag.Activity == DeerActivity.Impaling && !world.Deaths.CanSkipMorning,
            "a charge reaching a player at 50 health should be fatal and start the impale");
        var corpse = world.ThingsOf(ThingKind.HumanCorpse).Single();
        Require(corpse.HumanCorpse?.ImpalingStag == stag.Id && world.ThingsOf(ThingKind.Grave).Count == 0,
            "there should be no recovery box while the stag holds the player");

        var updates = new WorldUpdates().Capture(world);
        var sharedBody = WorldUpdates.Read<Thing>(updates[new EntryKey(EntryKey.Thing, corpse.Id)]);
        var sharedStag = WorldUpdates.Read<ValleyDeer>(updates[new EntryKey(EntryKey.Deer, stag.Id)]);
        Require(sharedBody.HumanCorpse == corpse.HumanCorpse && sharedStag.Activity == stag.Activity && sharedStag.Until == stag.Until,
            "a guest should receive both the impaling stag and the body's death time");

        const float midThrow = DeerDefense.ImpaleRelease + .2f;
        SafeTick(world, midThrow, step: 1f / 60);
        Require(world.ThingsOf(ThingKind.Grave).Count == 0, "there should be no recovery box during the throw");
        world.Deserialize(world.Serialize());
        Require(world.Dead && world.Deer.Find(stag.Id)?.Activity == DeerActivity.Impaling &&
            world.Find(corpse.Id)?.HumanCorpse == corpse.HumanCorpse, "saving during the impale should keep the body, stag and attack timing");
        SafeTick(world, DeerDefense.ImpaleSeconds - midThrow - .06f, step: 1f / 60);
        Require(world.ThingsOf(ThingKind.Grave).Count == 0, "the body should settle before the box appears");
        SafeTick(world, .25f, step: 1f / 60);
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(world.Find(corpse.Id)?.Inventory.Count == 0, "the body should not keep a second copy of the pack");
        var landing = world.CombatCorpses.Landing(corpse, corpse.HumanCorpse.Value.FallYaw);
        var beside = box.Pos - corpse.Pos - new Vector2(landing.X, landing.Z);
        Require(box.HumanCorpseId == corpse.Id && box.Inventory["wood"] == 1 && world.CanStandDry(box.Pos) &&
            beside.Length() is > .55f and < 1.05f && Math.Abs(beside.Y) > .55f,
            $"the belongings should land beside the body after loading mid-throw, found the box at offset {beside}");
        var snapshot = new WorldUpdates().Capture(world);
        var sharedBox = WorldUpdates.Read<Thing>(snapshot[new EntryKey(EntryKey.Thing, box.Id)]);
        Require(sharedBox.Pos == box.Pos && sharedBox.Inventory["wood"] == 1 && sharedBox.HumanCorpseId == corpse.Id,
            "the guest should see the same box with its contents beside the body");
        Require(world.Deer.Find(stag.Id)?.Activity == DeerActivity.Recovering && world.ThingsOf(ThingKind.HumanCorpse).Count == 1 && world.Deaths.CanSkipMorning,
            "the stag should release one body before recovering");
    }

    private static void CheckTheImpaledBodyFollowsTheTineUntilRelease() {
        var body = (HumanCorpseProp)WorldModels.Build(new Thing {
            Kind = ThingKind.HumanCorpse,
            HumanCorpse = new(HumanCorpseKind.Player, 0, 0, 0, ImpalingStag: 1)
        });
        try {
            var tine = new Vector3(.1f, 1.5f, -.1f);
            var moved = new Vector3(.30f, -.07f, .2f);
            const float held = .78f;
            body.ShowAge(held, 0, (tine, tine));
            var heldAt = body.Rig.Root.Transform;
            body.ShowAge(held, 0, (tine + moved, tine));
            Require((body.Rig.Root.Position - heldAt.Origin).IsEqualApprox(moved),
                "the held player should follow the antler through the shake");
            body.ShowAge(held + .12f, 0, (tine + moved, tine));
            Require(!body.Rig.Root.Basis.IsEqualApprox(heldAt.Basis), "the player should swing while staying attached");

            body.LandAt(Vector3.Right * 1.8f);
            const float released = DeerDefense.ImpaleRelease + .09f;
            body.ShowAge(released, 0, (tine + moved, tine));
            var airborne = body.Rig.Root.Transform;
            body.ShowAge(released, 0, (tine + moved * 2, tine + moved));
            Require(body.Rig.Root.Transform.IsEqualApprox(airborne), "the released player should move independently of the stag");
            var flung = body.Rig.ShownPose;
            body.ShowAge(released + .17f, 0);
            Require(body.Rig.ShownPose.KneeL != flung.KneeL && body.Rig.ShownPose.RaiseR != flung.RaiseR,
                "the arms and legs should keep swinging after the stag lets go");

            body.ShowAge(DeerDefense.ImpaleSeconds - .08f, 0);
            var hip = body.Rig.Root.Transform * body.Rig.LegJoints(true).Hip;
            var boot = body.Rig.Root.Transform * body.Rig.BootSole(true).Heel;
            body.ShowAge(DeerDefense.ImpaleSeconds, 0);
            var restingHip = body.Rig.Root.Transform * body.Rig.LegJoints(true).Hip;
            Require(hip.DistanceTo(restingHip) < .04f && boot.Y > (body.Rig.Root.Transform * body.Rig.BootSole(true).Heel).Y,
                "the hips should land before the boots settle");
        } finally { body.Root.Free(); }
    }

    private static void CheckAnAxeCanInterruptAStagsChargeWarning(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 1.62f;
        SafeTick(world, .12f);
        Require(stag.Activity == DeerActivity.ChargeWarning, "a stag with support should lower its antlers before charging");
        float before = stag.Health;
        Give(world, "steel_axe");
        world.Attack(Vector2.Right, "steel_axe");
        SafeTick(world, .52f);
        Require(stag.Health < before && stag.Activity == DeerActivity.Fleeing, "an axe blow should hurt the stag and break off the charge");
    }

    private static void CheckAFleeingDeerAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 18);
        world.Player = stag.Pos - Vector2.Right * 3;
        SafeTick(world, .03f);
        Require(stag.Activity == DeerActivity.Fleeing, "the lone stag should have started running before sampling the ticks");
        var start = stag.Pos;
        AllocationChecks.Check("tick: fleeing deer", () => {
            // Keep the chase on the same piece of valley so it cannot cross into the lake or end at the mountain refuge.
            stag.Pos = start;
            world.Tick(1f / 60);
        }, runs: 240);
        Require(stag.Activity == DeerActivity.Fleeing && stag.Pos != start, "the sampled ticks should include a deer running");
    }
}
