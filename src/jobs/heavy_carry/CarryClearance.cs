using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Room for a load and its carriers to pass between buildings, water and standing trunks.</summary>
internal readonly struct CarryClearance {
    private const float Step = .2f, BodyRadius = .29f, CellSize = 4;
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
        return FitsRectangle(pose.At, along, across, new Vector2(Load.Length, Load.Width), null);
    }

    internal bool FitsRectangle(CarryPose pose, Vector2 size, Thing actor) {
        var along = Vector2.FromAngle(pose.Angle);
        return FitsRectangle(pose.At, along, along.Orthogonal(), size, actor);
    }

    private bool FitsRectangle(Vector2 center, Vector2 along, Vector2 across, Vector2 size, Thing? actor) {
        if (!TreesClear(center, along, across, size * .5f, people: actor == null)) return false;
        int pieces = Mathf.CeilToInt(size.X / Step);
        int rows = actor == null ? 2 : Math.Max(2, Mathf.CeilToInt(size.Y / Step));
        var edge = across * (size.Y * .5f);
        for (int i = 0; i <= pieces; i++) {
            var at = center + along * (i * size.X / pieces - size.X * .5f) - edge;
            for (int row = 0; row <= rows; row++)
                if (!Dry(at + across * (row * size.Y / rows), actor)) return false;
        }
        return true;
    }

    private bool TreesClear(Vector2 center, Vector2 along, Vector2 across, Vector2 halfSize, bool people) {
        float room = (people ? Load.CarrierDistance + BodyRadius : Math.Max(halfSize.X, halfSize.Y)) + 1;
        var min = Cell(center - Vector2.One * room);
        var max = Cell(center + Vector2.One * room);
        if (trees == null) {
            foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
                var cell = Cell(tree.Pos);
                if (cell.X < min.X || cell.X > max.X || cell.Y < min.Y || cell.Y > max.Y || TreePlanting.IsYoung(tree)) continue;
                if (TreeIntersects(tree, tree.Pos - center, along, across, halfSize, people)) return false;
            }
            return true;
        }
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++) {
                if (!trees.TryGetValue(new Vector2I(x, y), out var nearby)) continue;
                foreach (var tree in nearby) {
                    if (world.Find(tree.Id) != tree) continue;
                    if (TreeIntersects(tree, tree.Pos - center, along, across, halfSize, people)) return false;
                }
            }
        return true;
    }

    private bool TreeIntersects(Thing tree, Vector2 delta, Vector2 along, Vector2 across, Vector2 halfSize, bool people) {
        float down = Mathf.Abs(delta.Dot(along)), side = Mathf.Abs(delta.Dot(across));
        float trunk = TreePlanting.TrunkRadius(tree.Id, tree.TreeStage);
        return down <= halfSize.X + trunk && side <= halfSize.Y + trunk
            || people && new Vector2(down - Load.CarrierDistance, side).LengthSquared() < (trunk + BodyRadius) * (trunk + BodyRadius);
    }

    private bool Dry(Vector2 at, Thing? actor = null) => world.CanStand(at, actor)
        && !Terrain.InLake(at) && !BadlandsTerrain.InWater(at) && (actor == null || !Terrain.Sea(at)) && world.WaterDepth(at) <= .04f;
}
