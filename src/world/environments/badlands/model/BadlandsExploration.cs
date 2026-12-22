using Godot;

namespace ChopChopMeow;

/// <summary>One bit per Badlands tile, on the same whole-metre grid as the Valley's exploration fog.</summary>
internal static class BadlandsExploration {
    private static readonly Rect2 Region = BadlandsTerrain.Footprint;
    internal static readonly Rect2I Tiles = new(Terrain.TileAt(Region.Position), (Vector2I)Region.Size + Vector2I.One);
    internal static int Bytes => (Tiles.Size.X * Tiles.Size.Y + 7) / 8;

    internal static bool Seen(byte[]? explored, Vector2 point) {
        if (explored == null || !BadlandsTerrain.Contains(point)) return false;
        var tile = Terrain.TileAt(point);
        int index = Index(tile);
        return (explored[index / 8] & (1 << (index % 8))) != 0;
    }

    /// <summary>Uncovers tiles inside the player's existing sight circle.</summary>
    internal static bool Look(World world, float radius) {
        var p = world.Player;
        if (!Region.Grow(radius).HasPoint(p)) return false;
        var from = new Vector2I(Mathf.CeilToInt(p.X - radius), Mathf.CeilToInt(p.Y - radius)).Max(Tiles.Position);
        var to = new Vector2I(Mathf.FloorToInt(p.X + radius), Mathf.FloorToInt(p.Y + radius)).Min(Tiles.End - Vector2I.One);
        var explored = world.S.BadlandsExplored ??= new byte[Bytes];
        float radiusSquared = radius * radius;
        bool changed = false;
        for (int y = from.Y; y <= to.Y; y++)
            for (int x = from.X; x <= to.X; x++) {
                int index = Index(new Vector2I(x, y));
                byte bit = (byte)(1 << (index % 8));
                if ((explored[index / 8] & bit) != 0 || p.DistanceSquaredTo(new Vector2(x, y)) > radiusSquared) continue;
                explored[index / 8] |= bit;
                changed = true;
            }
        return changed;
    }

    private static int Index(Vector2I tile) => (tile.Y - Tiles.Position.Y) * Tiles.Size.X + tile.X - Tiles.Position.X;
}
