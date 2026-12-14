using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static SawingStationSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SawingThroughput {
    private const float PickupReach = 1.35f;
    private readonly record struct Result(float Elapsed, float Carry, float Cut);

    internal static void Compare(GameData data, Vector2 center) {
        foreach (float distance in (ReadOnlySpan<float>)[1.5f, 8]) {
            var onGround = WithHandheldSaws(data, center, distance);
            var onFrame = WithSawingStation(data, center, distance);
            GD.Print(FormattableString.Invariant(
                $"Sawing throughput for 40 Wood planks, field centered {distance:F1} m beyond the delivery area: handheld {onGround.Elapsed:F2} s elapsed, {onGround.Elapsed * 2:F2} person-seconds; station {onFrame.Elapsed:F2} s elapsed, {onFrame.Elapsed * 2:F2} person-seconds ({onFrame.Carry:F2} s on delivery orders, {onFrame.Cut:F2} s active cutting)."));
        }
    }

    private static (Vector2 First, Vector2 Second, Vector2 Start) Field(Vector2 center, float distance) {
        var mid = center + Vector2.Right * (2.05f + distance);
        return (mid + Vector2.Up * 1.9f, mid + Vector2.Down * 1.9f, mid + Vector2.Right * 1.5f);
    }

    private static Result WithHandheldSaws(GameData data, Vector2 center, float distance) {
        var world = EmptyWorld(data);
        var (firstAt, secondAt, start) = Field(center, distance);
        var first = world.Add(ThingKind.Log, firstAt, 21, Mathf.Pi / 2);
        var second = world.Add(ThingKind.Log, secondAt, 21, Mathf.Pi / 2);
        var one = world.Me;
        var two = world.Arrive("second-sawyer", 12);
        Give(one, HandheldSaw.Item);
        Give(two, HandheldSaw.Item);
        one.Selected = two.Selected = HandheldSaw.Item;
        one.Pos = start + Vector2.Up * .45f;
        two.Pos = start + Vector2.Down * .45f;
        var firstStand = HandheldSaw.Stand(world, first, one.Pos)!.Value;
        var secondStand = HandheldSaw.Stand(world, second, two.Pos)!.Value;
        float elapsed = Advance(world, 25, () => {
            world.As(one, () => HandheldStep(world, first, firstStand));
            world.As(two, () => HandheldStep(world, second, secondStand));
            return one.Backpack["planks"] == 20 && two.Backpack["planks"] == 20;
        });
        return new(elapsed, 0, 8);
    }

    private static void HandheldStep(World world, Thing log, Vector2 stand) {
        if (world.Find(log.Id) != null) {
            if (world.Player.DistanceSquaredTo(stand) > .0025f) WalkPlayer(world, stand);
            else world.Gather(log, TickSeconds);
            return;
        }
        foreach (var planks in world.ThingsOf(ThingKind.LoosePlanks))
            if (planks.Pos == log.Pos) {
                if (world.Player.DistanceSquaredTo(log.Pos) > PickupReach * PickupReach) WalkPlayer(world, log.Pos);
                else world.Gather(planks, 0);
                break;
            }
    }

    private static Result WithSawingStation(GameData data, Vector2 center, float distance) {
        var world = EmptyWorld(data);
        var station = PlaceSawingStation(world, center);
        var (firstAt, secondAt, start) = Field(center, distance);
        var first = world.Add(ThingKind.Log, firstAt, 21, Mathf.Pi / 2);
        var second = world.Add(ThingKind.Log, secondAt, 21, Mathf.Pi / 2);
        var worker = AddWorker(world, start + Vector2.Down * .45f);
        world.Player = start + Vector2.Up * .45f;
        world.SetDuty(worker, station, JobKind.Saw, true);
        float carry = 0, elapsed = 0, cut = 0;
        foreach (var log in (ReadOnlySpan<Thing>)[first, second]) {
            float delivery = DeliverLog(world, station, log, true);
            carry += delivery;
            elapsed += delivery;
            int end = SawingStation.OpenEnd(station, world.Player);
            var stand = SawingStation.Stand(station, end);
            elapsed += WalkPlayerTo(world, stand);
            world.SawingStation.Join(station, end);
            elapsed += Advance(world, 10, () => station.Sawing.Cutting);
            float sawing = Advance(world, 4, () => station.Sawing.LogWood == 0) + TickSeconds;
            elapsed += sawing - TickSeconds;
            cut += sawing;
            var output = world.ThingsOf(ThingKind.LoosePlanks)[0];
            elapsed += WalkPlayerTo(world, new Vector2(output.Pos.X, stand.Y));
            elapsed += WalkPlayerTo(world, output.Pos, PickupReach);
            world.Gather(output, 0);
        }
        Require(world.Backpack["planks"] == 40, "the station crew should pick up 40 Wood planks from the two delivered Logs");
        return new(elapsed, carry, cut);
    }
}
