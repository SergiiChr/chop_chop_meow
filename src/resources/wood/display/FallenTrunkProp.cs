using System;
using System.Threading.Tasks;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// The trunk of a felled tree, drawn as thick and as crooked as it stood, with the bare wood of its cut and of its broken branches.
/// It comes down with the tree and then sinks to the ground as the crown breaks off it.
/// </summary>
internal sealed class FallenTrunkProp : Prop {
    private readonly Task<TrunkShape> cut;
    private Thing trunk;
    private readonly float halfLength;
    private World? world;
    private bool built;
    private float drawn, butt, tip;
    /// <summary>How much higher than a straight trunk a crooked one lies, so no part of it is in the ground.</summary>
    private float lift;
    private Aabb hitBox;
    private Vector3 axeMark;
    /// <summary>Where the tree's model goes in this one, and where its trunk lies once it is down.</summary>
    private Transform3D fromTree;
    private Transform3D lies, tree;
    private bool falling;

    /// <param name="falling">Whether its tree is still coming down, so there is time to cut the trunk out in the background.</param>
    internal FallenTrunkProp(Thing trunk, bool falling = false) {
        this.trunk = trunk;
        halfLength = FallenTrunk.Length(trunk.Remaining) * .5f;
        var (species, variant) = WorldModels.TreeLook(trunk.OfTree);
        float length = halfLength * 2 / Scale;
        cut = FallenTrunk.OfMangrove(trunk) ? MangroveShape.Trunk(variant, length) : Tree3DShape.Trunk(species, variant, length);
        // A recording draws frames as fast as it can, so it waits here rather than show a trunk late.
        if (!falling || OS.HasFeature("movie")) Finish();
    }

    private float Scale => TreePlanting.BaseScale(trunk.OfTree) * TreePlanting.GrowthScale(trunk.TreeStage);

    /// <summary>Puts the trunk together, waiting for it if it is not cut yet.</summary>
    private void Finish() {
        if (built) return;
        built = true;
        var shape = cut.GetAwaiter().GetResult();
        float scale = Scale;
        var (species, variant) = WorldModels.TreeLook(trunk.OfTree);
        var wood = new Node3D();
        Body.AddChild(wood);
        if (FallenTrunk.OfMangrove(trunk)) Add(wood, shape.Bark, MangroveShape.Bark, Vector3.Zero);
        else Tree3DShape.AddTrunk(wood, species, variant, shape);
        Add(wood, shape.Ends, Wood("cb9a63"), Vector3.Zero);

        var line = shape.Line;
        (butt, tip) = (line[0].Radius * scale, line[^1].Radius * scale);
        // The side the tree fell to lies underneath. Its crooked middle line is laid along the ground from end to end.
        var toward = new Vector3(MathF.Cos(trunk.Rotation), 0, MathF.Sin(trunk.Rotation)).Rotated(Vector3.Up, -Mathf.DegToRad(WorldModels.Turn(trunk.OfTree)));
        var laid = new Basis(Vector3.Right, Vector3.Down, Vector3.Forward) * new Basis(Vector3.Up, toward, Vector3.Up.Cross(toward)).Transposed();
        var chord = laid * (line[^1].Middle - line[0].Middle);
        laid = new Basis(new Quaternion(chord.Normalized(), Vector3.Right)) * laid;
        drawn = chord.Length() * scale;
        fromTree = new Transform3D(laid.Scaled(Vector3.One * scale), Vector3.Left * halfLength - laid * line[0].Middle * scale);
        wood.Transform = fromTree;

        var middle = fromTree * line[0].Middle;
        foreach (var ring in line) {
            var at = fromTree * ring.Middle;
            float radius = ring.Radius * scale;
            lift = Math.Max(lift, radius - at.Y - Mathf.Lerp(butt, tip, (at.X + halfLength) / drawn));
            if (Math.Abs(at.X) <= Math.Abs(middle.X)) (middle, axeMark) = (at, at + Vector3.Up * radius);
            var around = new Aabb(at - Vector3.One * (radius + .06f), Vector3.One * (2 * radius + .12f));
            hitBox = hitBox.Size == Vector3.Zero ? around : hitBox.Merge(around);
        }
    }

    /// <summary>Whether its tree was still falling when it was last placed, so it is not put together yet.</summary>
    internal bool Awaited => !built;

    /// <summary>Lays the trunk where it belongs. One whose tree is still falling is put together once it has been cut out.</summary>
    internal void Place(World world, Thing trunk) {
        (this.world, this.trunk) = (world, trunk);
        if (!built && !cut.IsCompleted && world.TreeFalls.Find(trunk.OfTree) != null) return;
        Finish();
        Lay(world);
    }

    private void Lay(World world) {
        var way = Vector2.FromAngle(trunk.Rotation);
        var from = trunk.Pos - way * halfLength;
        float first = world.WalkingHeight(from) + butt, last = world.WalkingHeight(from + way * drawn) + tip;
        float middle = Math.Max(0, world.WalkingHeight(from + way * (drawn * .5f)) + (butt + tip) * .5f - (first + last) * .5f);
        var axis = new Vector3(way.X, (last - first) / drawn, way.Y).Normalized();
        var across = new Vector3(-way.Y, 0, way.X);
        lies = new Transform3D(new Basis(axis, across.Cross(axis).Normalized(), across), WorldView.To3(from, first + middle + lift) + axis * halfLength);
        if (!falling) Root.Transform = lies;
    }

    /// <summary>Where the trunk is in the tree, whose model stands at <see cref="tree"/>.</summary>
    private Transform3D InTree => (tree * fromTree.AffineInverse()).Orthonormalized();

    /// <summary>Holds the trunk where it is in the falling tree, whose model stands at <paramref name="tree"/>.</summary>
    internal void Ride(Transform3D tree) {
        (falling, this.tree) = (true, tree);
        if (built) Root.Transform = InTree;
    }

    /// <summary>
    /// Sinks the trunk from where the tree came down to where it lies, by a <paramref name="share"/> of the way.
    /// Returns where the tree's model stands by then, so the breaking crown goes down with it.
    /// </summary>
    internal Transform3D Sink(float share) {
        if (!built) { Finish(); Lay(world!); }
        Root.Transform = InTree.InterpolateWith(lies, share);
        falling = share < 1;
        return Root.Transform * fromTree;
    }

    /// <summary>Whether it has come down and lies still.</summary>
    internal bool AtRest => built && !falling;

    internal Vector3 AxeMark => Body.ToGlobal(axeMark);

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        distance = float.MaxValue;
        if (!Body.Visible || !AtRest) return false;
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, hitBox, out distance);
    }
}
