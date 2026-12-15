using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The uncut length of bark with its broken branches and the exposed cut above the stump.</summary>
internal sealed class FallenTrunkProp : Prop {
    private readonly float halfLength;
    private readonly Aabb hitBox;
    private const float Butt = FallenTrunk.Height * .5f, Tip = .15f;

    internal FallenTrunkProp(Thing trunk) {
        halfLength = FallenTrunk.Length(trunk.Remaining) * .5f;
        var bark = Wood("66442e");
        var cut = Wood("cb9a63");
        var across = new Vector3(0, 0, 90);
        Cylinder(Body, Tip, Butt, halfLength * 2, Vector3.Zero, bark, across, 11);
        Cylinder(Body, Butt * .86f, Butt * .86f, .012f, new Vector3(-halfLength - .005f, 0, 0), cut, across, 11);
        var branch = Cylinder(Body, .11f, .055f, .71f, new Vector3(halfLength * .58f, .13f, .25f), bark, new Vector3(63, 0, -28), 7);
        Cylinder(Body, .047f, .047f, .012f, branch.Position + branch.Basis.Y * .356f, cut, branch.RotationDegrees, 7);
        Cylinder(Body, .085f, .03f, .55f, new Vector3(halfLength * .87f, .10f, -.18f), bark, new Vector3(-71, 0, -26), 7);
        hitBox = new(new Vector3(-halfLength - .05f, -.30f, -.29f), new Vector3(2 * halfLength + .10f, .61f, .58f));
    }

    internal void Place(World world, Thing thing) {
        var way = Vector2.FromAngle(thing.Rotation);
        float first = world.WalkingHeight(thing.Pos - way * halfLength) + Butt;
        float last = world.WalkingHeight(thing.Pos + way * halfLength) + Tip;
        var axis = new Vector3(way.X, (last - first) / (2 * halfLength), way.Y).Normalized();
        var across = new Vector3(-way.Y, 0, way.X);
        Root.Position = WorldView.To3(thing.Pos, Mathf.Max(world.WalkingHeight(thing.Pos) + (Butt + Tip) * .5f, (first + last) * .5f));
        Root.Basis = new Basis(axis, across.Cross(axis).Normalized(), across);
    }

    internal Vector3 AxeMark => Body.ToGlobal(Vector3.Up * ((Butt + Tip) * .5f));

    internal bool Pick(Vector3 origin, Vector3 ray, out float distance) {
        distance = float.MaxValue;
        if (!Body.Visible) return false;
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * ray, hitBox, out distance);
    }
}
