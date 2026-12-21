using Godot;

namespace ChopChopMeow;

/// <summary>Sets up a logged or forested cave visit and runs its dawn ticks before the camera starts.</summary>
internal static class BatReview {
    public static void Prepare(World world) {
        int nights = (int)Launch.Number("--bat-nights", 0);
        bool logged = Launch.Has("--bat-logged");
        if (nights <= 0 && !logged) return;
        var habitat = BatHabitats.Regions[BatHabitats.Valley];
        if (logged) world.S.Things.RemoveAll(tree => tree.Kind == ThingKind.Tree && habitat.Contains(tree.Pos));
        for (int night = 0; night <= nights; night++) {
            GD.Print($"Bat habitat {(logged ? "logged" : "forested")}, after {night} nights: {world.Bats.Population(BatHabitats.Valley)} bats");
            if (night == nights) break;
            world.S.Time = world.Day * world.Data.DaySeconds - .25f;
            world.Tick(.5f, sleeping: true);
        }
    }
}
