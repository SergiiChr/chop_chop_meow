using Godot;

namespace ChopChopMeow;

/// <summary>A repeatable walk across a timber lip of any height under the game's standing and movement rules.</summary>
internal sealed partial class SurfaceCrossingReview : Node3D, IWalkingSurface {
    private const float HalfWidth = 3.6f, Length = 4.5f, Approach = 1.65f;
    private static readonly Vector2 Inward = PlayerControl.KeyDirection(0, -1);
    private static readonly Vector2 Across = Inward.Orthogonal();
    private Vector2 edge;
    private float top;

    internal void SetUp(World world, WorldView view, Vector2 edgePoint, float change, float angle, bool walk, bool stopOnCommit,
        float? wolfStart = null) {
        edge = edgePoint;
        top = Mathf.Abs(change);
        var direction = (change > 0 ? Inward : -Inward).Rotated(Mathf.DegToRad(angle));
        world.WalkingSurfaces.Add(this);
        world.Player = edge - direction * Approach;
        if (wolfStart is float distance) {
            // At dusk with the dens shut, one wolf hunts the player standing on the far side of the lip.
            world.S.Time = world.Data.DaySeconds * (world.Data.DuskStarts + .01f);
            world.S.DensOut = (1 << WolfPatrols.Dens.Length) - 1; world.S.DenHours = 24;
            world.Player = edge + direction * 3;
            world.S.Wolves.Add(new Wolf {
                Pos = edge - direction * distance,
                Heading = direction.Angle(),
                Target = world.Me.Id,
                Health = world.Data.WolfHealth
            });
        } else if (walk)
            AddChild(new SurfaceCrossingWalk {
                World = world,
                View = view,
                Edge = edge,
                Direction = direction,
                StopOnCommit = stopOnCommit
            });

        Position = WorldView.To3(edge, 0);
        Rotation = Vector3.Up * ActorAnimation.Yaw(Inward, 0);
        const float cap = .045f, seam = .003f;
        ModelKit.Box(this, new Vector3(2 * HalfWidth, top - cap + .08f, Length),
            new Vector3(0, (top - cap - .08f) / 2, Length / 2), ModelKit.Stone("77746a"));
        var planks = new[] { ModelKit.Wood("a77a50"), ModelKit.Wood("b4865b"), ModelKit.Wood("a27950") };
        const int rows = 18;
        float width = Length / rows;
        for (int i = 0; i < rows; i++)
            ModelKit.Box(this, new Vector3(2 * HalfWidth, cap, width - seam), new Vector3(0, top - cap / 2, width * (i + .5f)),
                planks[i % planks.Length]);
    }

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) {
        var offset = at - edge;
        float across = Mathf.Abs(offset.Dot(Across)), inward = offset.Dot(Inward);
        const float reach = 2.1f;
        nearby = across <= HalfWidth + reach && inward >= -reach && inward <= Length + reach;
        return across <= HalfWidth && inward >= 0 && inward <= Length ? top : null;
    }
}
