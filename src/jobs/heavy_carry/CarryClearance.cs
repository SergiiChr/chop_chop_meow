using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Room for a load and both carriers to stand or pass, including trunks the load cannot pass through.</summary>
internal readonly struct CarryClearance {
    internal const float BodyRadius = .29f;
    private const float Step = .2f, CellSize = 4;
    private readonly World world;
    internal readonly HeavyLoad Load;
    private readonly Dictionary<Vector2I, List<Thing>>? trees;

    // Route searches reuse an index over many steps. Checking positions at one cut can scan the existing tree list.
    internal CarryClearance(World world, HeavyLoad load, bool indexTrees = true) {
        this.world = world;
        Load = load;
        if (!indexTrees) return;
        trees = new();
        foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
            if (TreePlanting.IsYoung(tree)) continue;
            var cell = Cell(tree.Pos);
            if (!trees.TryGetValue(cell, out var inCell)) trees[cell] = inCell = [];
            inCell.Add(tree);
        }
    }

    private static Vector2I Cell(Vector2 at) => new(Mathf.FloorToInt(at.X / CellSize), Mathf.FloorToInt(at.Y / CellSize));

    internal bool Between(CarryPose from, CarryPose to) {
        int slices = Math.Max(1, Mathf.CeilToInt(HeavyCarryRoute.Travel(Load, from, to) / Step));
        for (int i = 1; i <= slices; i++) {
            var next = HeavyCarryRoute.Between(from, to, 1f / (slices - i + 1));
            if (!Fits(next)) return false;
            for (int end = 0; end < 2; end++) {
                var foot = Load.End(from.At, from.Angle, end != 0);
                var step = Load.End(next.At, next.Angle, end != 0);
                if (!SurfaceCrossing.RouteOpen(world, foot, step, LedgeRule.HandsFull)) return false;
            }
            from = next;
        }
        return true;
    }

    internal bool Fits(CarryPose pose) {
        var along = Vector2.FromAngle(pose.Angle);
        var across = along.Orthogonal();
        var reach = along * Load.CarrierDistance;
        for (int side = -1; side <= 1; side += 2) {
            var foot = pose.At + reach * side;
            if (!Dry(foot) || !Dry(foot + along * (side * BodyRadius)) || !Dry(foot + across * BodyRadius) || !Dry(foot - across * BodyRadius)) return false;
        }
        if (Mathf.Abs(world.WalkingHeight(pose.At + reach) - world.WalkingHeight(pose.At - reach)) > .55f) return false;
        if (!TreesClear(pose, along, across)) return false;
        int pieces = Mathf.CeilToInt(Load.Length / Step);
        var edge = across * (Load.Width * .5f);
        for (int i = 0; i <= pieces; i++) {
            var at = pose.At + along * (i * Load.Length / pieces - Load.HalfLength);
            if (!Dry(at) || !Dry(at - edge) || !Dry(at + edge)) return false;
        }
        return true;
    }

    private bool TreesClear(CarryPose pose, Vector2 along, Vector2 across) {
        float room = Load.CarrierDistance + BodyRadius + 1;
        var min = Cell(pose.At - Vector2.One * room);
        var max = Cell(pose.At + Vector2.One * room);
        if (trees == null) {
            foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
                var cell = Cell(tree.Pos);
                if (cell.X < min.X || cell.X > max.X || cell.Y < min.Y || cell.Y > max.Y || TreePlanting.IsYoung(tree)) continue;
                if (TreeIntersects(tree, tree.Pos - pose.At, along, across)) return false;
            }
            return true;
        }
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++) {
                if (!trees.TryGetValue(new Vector2I(x, y), out var nearby)) continue;
                foreach (var tree in nearby) {
                    if (world.Find(tree.Id) != tree) continue;
                    if (TreeIntersects(tree, tree.Pos - pose.At, along, across)) return false;
                }
            }
        return true;
    }

    private bool TreeIntersects(Thing tree, Vector2 delta, Vector2 along, Vector2 across) {
        float down = Mathf.Abs(delta.Dot(along)), side = Mathf.Abs(delta.Dot(across));
        float trunk = TreePlanting.TrunkRadius(tree.Id, tree.TreeStage);
        return down <= Load.HalfLength + trunk && side <= Load.Width * .5f + trunk
            || new Vector2(down - Load.CarrierDistance, side).LengthSquared() < (trunk + BodyRadius) * (trunk + BodyRadius);
    }

    private bool Dry(Vector2 at) => world.CanStandDry(at) && world.WaterDepth(at) <= .04f;
}
