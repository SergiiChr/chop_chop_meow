using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;
using static CabinSteps;
using static SetupSteps;
using static StrawBedSteps;
using static WorldSteps;

public static class StrawBedChecks {
    public static void Run(GameData data) {
        Test(CheckStandingAcrossTheBedRimPlantsEachBootOnItsSurface, data);
        Test(CheckTakingApartAFreshBedGivesBackExactlyItsCost, data);
        Test(CheckAnHourOldBedReturnsNothing, data);
        Test(CheckABedDisappearsAfterThreeDaysEvenWithoutUse, data);
        Test(CheckAWolfCanWakeAStrawBedSleeper, data);
        Test(CheckLyingDownCancelsAnUnfinishedSwing, data);
        Test(CheckSleepingOnStrawNeedsThePlayerBesideTheBed, data);
        Test(CheckSoloStrawBedSleeperHasTimeToLieDownBeforeDawn, data);
        Test(CheckANearbyWolfKeepsTimeAtNormalSpeedWithoutStoppingHealing, data);
        Test(CheckAWolfComingIntoSightRestoresNormalSpeed, data);
        Test(CheckOnlyTheSleeperNearTheWolfHearsIt, data);
        Test(CheckMovementWaitsForTheStandingHandoff, data);
        Test(CheckCabinAndStrawBedSleepTogetherSpeedUpTime, data);
        Test(CheckExtraStepsOfFasterTimeStaySilent, data);
        Test(CheckBootsStayPlantedAndClearTheBed);
        Test(CheckWeightPassesSmoothlyFromThePalmToTheForearm);
        Test(CheckTheBurningTorchStaysVisibleBesideTheSleeper);
    }

    private static void CheckStandingAcrossTheBedRimPlantsEachBootOnItsSurface(GameData data) {
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world, Mathf.Pi / 2);
        world.Player = bed.ToWorld(new Vector2(StrawBed.HalfWidth - .02f, 0));
        Require(world.CanStand(world.Player), "a walker can straddle the rim of the rotated bed");
        var surface = new SurfaceStep();
        var rig = new ActorRig(ActorSkin.Player);
        try {
            for (int frame = 0; frame < 30; frame++)
                rig.Show(surface.Stand(world, new Pose(), world.Player, -bed.Rotation, 1 / 60f), null, false);
            var left = rig.BootSole(true);
            var right = rig.BootSole(false);
            float earth = surface.Height + Math.Min(left.Toe.Y, left.Heel.Y);
            float straw = surface.Height + Math.Min(right.Toe.Y, right.Heel.Y);
            Require(Math.Abs(earth) < .02f && Math.Abs(straw - StrawBed.Top) < .02f,
                $"each boot must stand on the surface beneath it at the bed rim: earth {earth:F3} m, straw {straw:F3} m");
        } finally { rig.Root.Free(); }
    }

    private static void CheckTakingApartAFreshBedGivesBackExactlyItsCost(GameData data) {
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world);
        Require(world.Backpack["leaves"] == 0, "building a straw bed spends all twenty leaves");
        Require(world.CanStand(bed.Pos), "the low bed should not block walking");
        world.Tick(data.HourSeconds - 1);
        Require(world.Construction.Dismantle(bed) && world.Find(bed.Id) == null, "taking down a fresh bed should remove it");
        Require(world.Backpack["grass"] == 0 && world.Backpack["leaves"] == 20, "a bed less than an hour old returns only twenty leaves");
    }

    private static void CheckAnHourOldBedReturnsNothing(GameData data) {
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world);
        world.Tick(data.HourSeconds);
        Require(world.Construction.Dismantle(bed) && world.Find(bed.Id) == null, "an hour-old bed can still come down");
        Require(world.Backpack["grass"] == 0 && world.Backpack["leaves"] == 0, "the refund window closes at one hour");
    }

    private static void CheckABedDisappearsAfterThreeDaysEvenWithoutUse(GameData data) {
        var world = EmptyWorld(data);
        world.Tick(data.HourSeconds);
        float built = world.Time;
        int id = StrawBedSteps.Build(world).Id;
        RunUntil(world, built + data.DaySeconds * 2);
        var loaded = new World(data, false);
        loaded.Deserialize(world.Serialize());
        RunUntil(loaded, built + data.DaySeconds * 3 - 1);
        Require(loaded.Find(id) != null, "the saved bed should still be there one second before three full days");
        loaded.Tick(1);
        Require(loaded.Find(id) == null, "an unused straw bed should fall apart after exactly three days, including time before saving");
        Require(loaded.Backpack["grass"] == 0 && loaded.Backpack["leaves"] == 0, "wearing out should not refund any materials");
    }

    private static void CheckAWolfCanWakeAStrawBedSleeper(GameData data) {
        var (world, _, _) = Hosted(data);
        var bed = StrawBedSteps.Build(world);
        RunUntilNight(world);
        world.Sleep.Start(bed);
        Require(world.Me.SleepingAt == bed.Id, "the host should start sleeping on the outdoor bed while the guest is awake");
        var wolf = PlaceWolf(world, new Wolf { Pos = bed.Pos + Vector2.Right, Target = world.Me.Id });
        WolfSteps.SnapTick(world, .8f);
        Require(world.Me.SleepingAt == 0 && world.Health < 100 && wolf.Target == world.Me.Id,
            "a wolf can bite a straw bed sleeper and wake them");
    }

    private static void CheckLyingDownCancelsAnUnfinishedSwing(GameData data) {
        foreach (bool sleep in new[] { false, true }) {
            var world = WolfSteps.AxeNight(data);
            world.Player = Terrain.Spawn;
            var bed = StrawBedSteps.Build(world);
            world.Player = bed.Pos;
            var wolf = WolfSteps.StillWolf(world, Vector2.Right * 1.1f);
            if (sleep) world.Player = Terrain.Spawn;
            world.Attack(Vector2.Right);
            if (sleep) world.Sleep.Start(bed);
            world.Tick(.5f);
            if (sleep) Require(world.Sleep.SleepingAt == bed.Id && wolf.Health == data.WolfHealth,
                "A swing started before lying down must not hit anything from the bed.");
            else Require(wolf.Health < data.WolfHealth, "The same swing while awake should reach the wolf from here.");
        }
    }

    private static void CheckSleepingOnStrawNeedsThePlayerBesideTheBed(GameData data) {
        var (world, _, _) = Hosted(data);
        var bed = StrawBedSteps.Build(world);
        world.Player = bed.Pos + Vector2.Right * 6;
        var far = world.Player;
        world.Sleep.Start(bed);
        Require(world.Me.SleepingAt == 0 && world.Player == far, "Sleep should not jump the player across a clearing.");
        world.Player = bed.Pos + Vector2.Right;
        world.Sleep.Start(bed);
        Require(world.Me.SleepingAt == bed.Id, "a player just beside the bed should be able to lie down.");
    }

    private static void CheckSoloStrawBedSleeperHasTimeToLieDownBeforeDawn(GameData data) {
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world);
        RunUntilPhase(world, .72f);
        RemoveWolves(world, _ => true);
        ShutDens(world);
        SetNeeds(world, 100, 100, 60);
        float time = world.Time;
        int day = world.Day;
        world.Sleep.Start(bed);
        world.Tick(.5f);
        Require(world.Me.SleepingAt == bed.Id && world.Time == time + .5f && world.Health > 60,
            "a solo sleeper should start healing with time to lie down before the clock speeds up.");
        world.Tick(StrawBed.LieDownSeconds - .5f);
        Require(world.Day == day && world.Me.SleepingAt == bed.Id, "dawn should leave time for the last frame to reach clients");
        world.Tick(.25f);
        Require(world.Day == day && world.Time > time + StrawBed.LieDownSeconds + .25f,
            "after lying down the clock should run faster, with intermediate frames still shown");
        UntilAllAwake(world);
        Require(world.Day == day + 1 && world.Me.SleepingAt == 0, "the clock should run faster to dawn once the sleeper lies down.");
    }

    private static void CheckANearbyWolfKeepsTimeAtNormalSpeedWithoutStoppingHealing(GameData data) {
        foreach (bool lit in new[] { false, true }) {
            var world = NightWorld(data);
            world.Player = Terrain.Spawn;
            var bed = StrawBedSteps.Build(world);
            RemoveWolves(world, _ => true);
            if (lit) world.Add(ThingKind.Campfire, bed.Pos).Burn = 90;
            PlaceWolf(world, new Wolf { Pos = bed.Pos + Vector2.Right * (data.SightRadius - .5f), Howl = 10 });
            SetNeeds(world, 100, 100, 60);
            var messages = new List<string>();
            world.Notify += messages.Add;
            float time = world.Time;
            world.Sleep.Start(bed);
            world.Tick(3);
            world.Tick(.25f);
            Require(world.Time == time + 3.25f && world.Sleep.SleepingAt == bed.Id,
                "a wolf in sight should keep a straw-bed sleeper at normal speed, even by firelight");
            Require(Mathf.IsEqualApprox(world.Health, 60.39f), "the sleeper should keep healing at the normal rate");
            Require(messages.FindAll(message => message == "You hear something").Count == 1,
                "a nearby wolf should warn the sleeper once, not on every tick");
        }
    }

    private static void CheckAWolfComingIntoSightRestoresNormalSpeed(GameData data) {
        var world = NightWorld(data);
        world.Player = Terrain.Spawn;
        var bed = StrawBedSteps.Build(world);
        RemoveWolves(world, _ => true);
        SetNeeds(world, 100, 100, 60);
        world.Sleep.Start(bed);
        var wolf = PlaceWolf(world, new Wolf { Pos = bed.Pos + Vector2.Left * (data.SightRadius + 7) });
        float time = world.Time;
        int frames = 0;
        while (!world.Sees(wolf.Pos) && frames++ < 240) world.Tick(1f / 60);
        Require(world.Time > time + frames / 60f && world.Time < time + 9 && world.Sees(wolf.Pos),
            "time should run faster until the wolf comes into sight, then return to normal speed while it is still far away");
        Require(world.Sleep.SleepingAt == bed.Id && world.Health > 60, "a wolf interrupting the speed-up should leave the player asleep and healing");
    }

    private static void CheckOnlyTheSleeperNearTheWolfHearsIt(GameData data) {
        var (world, guest, heard) = Hosted(data);
        var bed = StrawBedSteps.Build(world);
        var hut = world.Add(ThingKind.Hut, Terrain.Point(135, 0));
        StepInside(world, hut, guest);
        RunUntilNight(world);
        ShutDens(world);
        SetNeeds(world, 100, 100, 60); SetNeeds(guest, 100, 100, 60);
        world.Sleep.Start(bed);
        world.Tick(2.25f);
        var wolf = PatrolWolf(world, new Wolf { Pos = guest.Pos + Vector2.Right * 7, Stagger = 1 });
        var hostMessages = new List<string>();
        world.Notify += hostMessages.Add;
        float time = world.Time;
        world.As(guest, () => world.Sleep.Start(hut));
        world.Tick(.25f);
        Require(world.Sleep.SleepingAt == bed.Id && guest.SleepingAt == hut.Id && world.Time == time + .25f,
            "one sleeper hearing a wolf should hold the shared clock at normal speed without waking either sleeper");
        Require(heard.Contains("You hear something") && !hostMessages.Contains("You hear something"),
            "only the sleeper within sight radius of the wolf should see its warning");
        int day = world.Day;
        RemoveWolves(world, w => w == wolf);
        UntilAllAwake(world);
        Require(world.Day == day + 1 && world.Sleep.SleepingAt == 0 && guest.SleepingAt == 0,
            "once the wolf is gone, time should speed up to dawn for the two players who stayed asleep");
    }

    private static void CheckMovementWaitsForTheStandingHandoff(GameData data) {
        var (world, _, _) = Hosted(data);
        var bed = StrawBedSteps.Build(world, Mathf.Pi / 2);
        var rig = new ActorRig(ActorSkin.Player);
        var view = new StrawBedView();
        var actor = new ActorState();
        try {
            world.Sleep.Start(bed);
            Require(view.Show(rig, actor, world.Me, bed, StrawBed.LieDownSeconds), "a sleeper should lie down on the bed");
            world.Sleep.Wake();
            Require(view.Rising(world.Me), "movement must wait as soon as the sleeper wakes");
            float stride = 1f / 60;
            int frames = Mathf.CeilToInt(StrawBed.LieDownSeconds / stride);
            for (int frame = 1; frame < frames - 1; frame++)
                Require(view.Show(rig, actor, world.Me, null, stride) && view.Rising(world.Me), "movement must wait while either boot is still getting up");
            Require(!view.Show(rig, actor, world.Me, null, 3 * stride) && !view.Rising(world.Me),
                "walking should be available once the standing pose takes over");
            Require(Mathf.IsEqualApprox(actor.Yaw, -bed.Rotation), "the standing pose should take over facing the same way as the rise");
        } finally { rig.Root.Free(); }
    }

    private static void CheckCabinAndStrawBedSleepTogetherSpeedUpTime(GameData data) {
        var (world, guest, _) = Hosted(data);
        var bed = StrawBedSteps.Build(world);
        var hut = world.Add(ThingKind.Hut, world.Player + new Vector2(0, -5));
        StepInside(world, hut, guest);
        world.As(guest, world.Doorways.TurnKey);
        RunUntilPhase(world, data.DuskStarts + .02f);
        RemoveWolves(world, _ => true);
        ShutDens(world);
        SetNeeds(world, 100, 100, 60); SetNeeds(guest, 100, 100, 60);
        int day = world.Day;
        world.Sleep.Start(bed);
        world.Tick(10);
        Require(world.Day == day && world.Me.SleepingAt == bed.Id && Math.Abs(world.Health - 61.2f) < .02f,
            "a straw bed sleeper rests and heals while the guest stays awake");
        world.As(guest, () => world.Sleep.Start(hut));
        UntilAllAwake(world);
        Require(world.Day == day + 1 && world.Me.SleepingAt == 0 && guest.SleepingAt == 0,
            "sleeping at different kinds of bed should take both players to the next dawn");
    }

    /// <summary>While time runs faster only each frame's own step makes sounds, so they do not pile up at the faster rate.</summary>
    private static void CheckExtraStepsOfFasterTimeStaySilent(GameData data) {
        var world = EmptyWorld(data);
        var bed = StrawBedSteps.Build(world);
        var heard = Listen(world);
        world.Sleep.Start(bed);
        world.Tick(StrawBed.LieDownSeconds + 1);
        const float frame = 1f / World.TicksPerSecond;
        float step = data.HungerPerSecond * frame;
        // Hunger drops below the growl line in the frame's third step, one of the extra ones.
        SetNeeds(world, hunger: GameData.GrowlBelow + 2.5f * step, thirst: 100);
        float time = world.Time;
        heard.Clear();
        world.Tick(frame);
        Require(world.Time > time + 2.5f * frame && world.Hunger < GameData.GrowlBelow, "the frame should run extra steps past the growl line");
        Require(!heard.Contains("stomach_growl"), "a growl in an extra step of faster time should stay silent");
        world.Sleep.Wake();
        SetNeeds(world, hunger: GameData.GrowlBelow + .5f * step);
        world.Tick(frame);
        Require(heard.Contains("stomach_growl"), "the same growl should sound at normal speed");
    }

    private static void CheckBootsStayPlantedAndClearTheBed() {
        var rig = new ActorRig(ActorSkin.Player);
        var bed = new Thing { Kind = ThingKind.StrawBed, Pos = new Vector2(4, -2), Rotation = Mathf.Pi / 2 };
        try {
            StrawBedView.Draw(rig, bed, 0);
            var left = Sole(rig, true); var right = Sole(rig, false);
            int frames = Mathf.CeilToInt(StrawBed.LieDownSeconds * 60);
            for (int frame = 0; frame <= frames; frame++) {
                float down = (float)frame / frames;
                StrawBedView.Draw(rig, bed, down);
                RequireBootOnStraw(Sole(rig, true), left, down, .10f); RequireBootOnStraw(Sole(rig, false), right, down, .19f);
            }
        } finally { rig.Root.Free(); }
    }

    private static void CheckWeightPassesSmoothlyFromThePalmToTheForearm() {
        var rig = new ActorRig(ActorSkin.Player);
        var bed = new Thing { Kind = ThingKind.StrawBed, Rotation = Mathf.Pi };
        try {
            StrawBedView.Draw(rig, bed, StrawBedView.HandOn);
            var palm = Palm(rig, true);
            StrawBedView.Draw(rig, bed, StrawBedView.SecondHandOn);
            var secondPalm = Palm(rig, false);
            StrawBedView.Draw(rig, bed, StrawBedView.ForearmOn);
            var brace = Elbow(rig);
            StrawBedView.Draw(rig, bed, 0);
            var lastLeft = Palm(rig, true); var lastRight = Palm(rig, false);
            var lastElbow = Elbow(rig);
            int frames = Mathf.CeilToInt(StrawBed.LieDownSeconds * 60);
            for (int frame = 1; frame <= frames; frame++) {
                float down = (float)frame / frames;
                StrawBedView.Draw(rig, bed, down);
                var left = Palm(rig, true); var right = Palm(rig, false); var elbow = Elbow(rig);
                if (down >= StrawBedView.HandOn) RequireHandPlanted(left, palm, "leading", down);
                if (down is >= StrawBedView.SecondHandOn and <= StrawBedView.SecondHandOff) RequireHandPlanted(right, secondPalm, "trailing", down);
                if (down > StrawBedView.SecondHandOff) Require(right.Y >= StrawBed.Top,
                    $"the relaxed hand should stay above the straw at {down:F3}, got {right}");
                if (down >= StrawBedView.ForearmOn) Require(elbow.Y - StrawBed.Top is > .03f and < .057f,
                    $"the forearm should bear weight while the shoulder descends at {down:F3}, elbow is at {elbow}");
                if (down is >= StrawBedView.ForearmOn and <= StrawBedView.SecondHandOff) Require(elbow.DistanceTo(brace) < .05f,
                    $"the elbow should stay by its support point until the shoulder settles, moved {elbow.DistanceTo(brace):F3} m at {down:F3}");
                Require(left.DistanceTo(lastLeft) < .072f && right.DistanceTo(lastRight) < .072f && elbow.DistanceTo(lastElbow) < .072f,
                    $"neither hand nor the support elbow should jump between successive frames at phase {down:F3}, " +
                    $"steps were {left.DistanceTo(lastLeft):F3}, {right.DistanceTo(lastRight):F3}, {elbow.DistanceTo(lastElbow):F3} m");
                lastLeft = left; lastRight = right; lastElbow = elbow;
            }
        } finally { rig.Root.Free(); }
    }

    private static void CheckTheBurningTorchStaysVisibleBesideTheSleeper() {
        var rig = new ActorRig(ActorSkin.Player);
        var bed = new Thing { Kind = ThingKind.StrawBed, Rotation = Mathf.Pi / 2 };
        var torch = rig.Flame.GetParent<Node3D>();
        try {
            StrawBedView.Draw(rig, bed, .5f, lit: true);
            var braced = TorchAt(torch);
            Require(torch.Visible && braced.Y > 0 && braced.DistanceTo(Vector3.Zero) > .42f,
                "the lit torch should show beside the straw while the player braces with both hands");
            StrawBedView.Draw(rig, bed, 1, lit: true);
            Require(torch.Visible && TorchAt(torch).DistanceTo(braced) < .005f, "the torch should stay by the bed as the player lies down");
            rig.Show(new Pose(), null, false, lit: true);
            Require(torch.Visible && TorchAt(torch).DistanceTo(braced) > .20f, "standing again should return the lit torch to the player's hand");
        } finally { rig.Root.Free(); }
    }
}
