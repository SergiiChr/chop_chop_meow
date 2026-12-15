using Godot;

namespace ChopChopMeow;

/// <summary>Turns the Workshop's frame, running gear and fitted engine into a road vehicle.</summary>
internal static class SteamCarAssembly {
    internal const string Project = "steam_car";
    internal const int FrameFitted = 1, EquipmentFitted = 2, EngineFitted = 3;
    internal static readonly Vector3 EngineMount = new(0, .54f, .83f);

    internal static bool ExitUnoccupied(World world, Thing workshop) {
        // The person fitting the car stands off the lane. Anyone else can step aside before it rolls past.
        foreach (var player in world.Players)
            if (player.CaveFloor == null && InLane(workshop, player.Pos)) return false;
        foreach (var worker in world.Workers)
            if (world.Mines.PassageAt(worker.Pos) == null && !world.Ferries.Hides(worker) && InLane(workshop, worker.Pos)) return false;
        return true;
    }

    private static bool InLane(Thing workshop, Vector2 point) {
        var at = (point - workshop.Pos).Rotated(-workshop.Rotation);
        return Mathf.Abs(at.X) < SteamCars.HalfWidth + CaveMap.BodyRadius &&
            at.Y > -SteamCars.HalfLength - CaveMap.BodyRadius &&
            at.Y < WorkshopSite.CheckoutDepth + SteamCars.HalfLength + CaveMap.BodyRadius;
    }

    internal static bool Release(World world, Thing workshop, Vector2 at) {
        var car = world.Add(ThingKind.SteamCar, at, rotation: Mathf.AngleDifference(0, workshop.Rotation));
        // The last fitting stage already spent one engine on the shelf, including when that stage was saved.
        car.SteamCar!.Engine = new SteamEngineSlot(installed: true);
        world.SayToAll("A Steam car is ready outside the Workshop.");
        return true;
    }
}
