using ChopChopMeow;

internal static class CaveValleySteps {
    public static World Enter() {
        var world = new World(GameData.Create());
        world.Player = ValleyCaves.Entrance - ValleyCaves.Inward * 1.2f;
        for (int i = 0; i < 33; i++) world.MovePlayer(ValleyCaves.Inward * .12f);
        return world;
    }

    public static void PutInCave(World world, CaveLocation cave) {
        world.Me.Cave = cave;
        world.Player = ValleyCaves.Ground(ValleyCaves.Layout.Position(cave));
    }
}
