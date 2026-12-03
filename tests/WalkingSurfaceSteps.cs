using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>Raised and recessed walkable surfaces placed by the checks of people and wolves crossing ledges.</summary>
internal static class WalkingSurfaceSteps {
    internal sealed class FlatSurface(Vector2 edge) : IWalkingSurface {
        internal Vector2 Edge => edge;
        internal float Height { get; set; }
        internal float Slope { get; set; }

        internal Thing? Owner { get; set; }

        public Thing? OwnerAt(Vector2 at) => HeightAt(at, out _) != null ? Owner : null;

        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -2.2f && offset.X <= 6.2f && Mathf.Abs(offset.Y) <= 7.2f;
            return offset.X >= 0 && offset.X <= 4 && Mathf.Abs(offset.Y) <= 5 ? Height + offset.X * Slope : null;
        }
    }

    /// <summary>A high face with lower approaches off to one side.</summary>
    internal sealed class RampPlatform(Vector2 edge) : IWalkingSurface {
        internal float Top { get; init; } = 2.10f;

        public float? HeightAt(Vector2 at, out bool nearby) {
            var offset = at - edge;
            nearby = offset.X >= -2.2f && offset.X <= 6.2f && offset.Y >= -6.2f && offset.Y <= 10.2f;
            if (offset.X < 0 || offset.X > 4 || offset.Y < -4 || offset.Y > 8) return null;
            return Top * (1 - Mathf.Clamp((offset.Y - 4) / 4, 0, 1));
        }
    }

    internal static FlatSurface InstallSurface(World world) {
        var edge = Terrain.Spawn + new Vector2(5, 3);
        Require(World.Open(edge) && Terrain.LevelGroundAround(edge), "the fixture needs level, dry valley ground");
        var surface = new FlatSurface(edge);
        world.WalkingSurfaces.Add(surface);
        return surface;
    }
}
