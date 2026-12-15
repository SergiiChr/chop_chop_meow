using Godot;

namespace ChopChopMeow;

/// <summary>Draws the fitted parts and rolls the wheels by the distance the car actually travels.</summary>
internal sealed class SteamCarProp : Prop {
    internal readonly SteamCarShape Shape;
    private static readonly Aabb bounds = new(new(-SteamCars.HalfWidth, 0, -SteamCars.HalfLength),
        new(2 * SteamCars.HalfWidth, 1.45f, 2 * SteamCars.HalfLength));
    private bool placed;

    internal SteamCarProp() => Shape = new SteamCarShape(Body);

    internal void Sync(World world, Thing car, float dt, bool watched) {
        if (car.SteamCar is not { } state) return;
        var target = WorldView.To3(car.Pos, world.WalkingHeight(car.Pos));
        var before = Root.Position;
        float previous = Root.Rotation.Y;
        float blend = !placed || !watched || !world.Remote ? 1 : 1 - Mathf.Exp(-Net.GlideRate * dt);
        Root.Position = before.Lerp(target, blend);
        Root.Rotation = new Vector3(0, Mathf.LerpAngle(previous, -car.Rotation, blend), 0);
        float distance = placed && watched ? (Root.Position - before).Dot(Root.Basis.Z) : 0;
        float turn = placed && watched ? Mathf.AngleDifference(previous, Root.Rotation.Y) : 0;
        placed = true;
        int filled = 0;
        foreach (var cell in car.Inventory.Layout) if (cell.Count > 0) filled++;
        Shape.Stage(SteamCarAssembly.EngineFitted, state.Engine.Installed, filled, state.CoalBunker.Count > 0 || state.Engine.CoalLeft > 0);
        Shape.Move(distance, dt > 0 ? turn / (dt * 8) : 0, dt);
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * direction, bounds, out distance);
    }
}
