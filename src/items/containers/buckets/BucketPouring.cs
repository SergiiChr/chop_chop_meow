using Godot;

namespace ChopChopMeow;

/// <summary>
/// Pours out the selected bucket while the player holds the right mouse button, a liter every <see cref="LiterSeconds"/>:
/// onto open ground, where it is gone, or water into a farm plot or a planted sapling until it takes no more.
/// </summary>
public sealed class BucketPouring(World world) {
    public const float LiterSeconds = .5f;
    /// <summary>How close the player stands to the ground spot, or to the edge of a plot or sapling, to pour there.</summary>
    internal const float Reach = GroundHoles.Reach;

    /// <summary>The selected bucket while it holds water or jam, or null.</summary>
    internal string? SelectedBucket {
        get {
            string item = world.InHand != "" ? world.InHand : world.HotbarItem(world.ActiveHotbar);
            if (!Bucket.Is(item)) return null;
            int count = world.InHand != "" ? world.Backpack[item] : world.HotbarCount(world.ActiveHotbar);
            return count > 0 && Vessels.LitersIn(world.S.Backpack.Object(item)) > 0 ? item : null;
        }
    }

    /// <summary>Whether the selected bucket waters a thing: it holds water, and the thing is a farm plot or planted sapling with room for it.</summary>
    internal bool Waters(Thing t) => SelectedBucket is string bucket && Vessels.LiquidIn(world.S.Backpack.Object(bucket)) == Water.Liquid && WaterRoom(t) > 0;

    /// <summary>The liters of water a farm plot or a planted sapling still takes, 0 for anything else.</summary>
    internal int WaterRoom(Thing t) => t.Kind == ThingKind.Farm ? world.Farms.WaterRoom(t)
        : TreePlanting.NeedsWater(t) ? t.Inventory.Room(Water.Liquid) : 0;

    /// <summary>Whether the acting player stands close enough to pour into <paramref name="into"/>, or onto the ground at <paramref name="at"/> without one.</summary>
    internal bool InReach(Thing? into, Vector2 at) => into != null ? world.Near(into, World.Footprint(into.Kind) + Reach) : world.Player.DistanceTo(at) <= Reach;

    /// <summary>Starts a pour, numbered by the window that holds it, into a thing by its id, or onto the ground at <paramref name="at"/> for 0.</summary>
    public bool Begin(int target, Vector2 at, int attempt) {
        at = at.Round();
        var into = target != 0 ? world.Find(target) : null;
        if (attempt <= 0 || target != 0 && into == null || !InReach(into, at)) return false;
        if (Block(into, at) is string blocked) { world.Say(blocked); return false; }
        if (world.Forwarded(Verb.BeginPour, target, count: attempt, at: at)) return true;
        var player = world.S.Actor;
        Clear(player);
        player.PourAttempt = attempt;
        player.PourTarget = target;
        player.PouringTile = Terrain.TileIndex(Terrain.TileAt(at)) + 1;
        return true;
    }

    private string? Block(Thing? into, Vector2 at) {
        if (SelectedBucket == null) return "Select a bucket holding water or jam to pour it out.";
        if (into != null) return Waters(into) ? null : "There is nowhere to put that here.";
        return float.IsFinite(at.X) && float.IsFinite(at.Y) && Terrain.OnMap(Terrain.TileAt(at)) ? null : "Choose open ground.";
    }

    /// <summary>The acting player's pour goes on: a liter each <see cref="LiterSeconds"/>, until the bucket is empty, the plot or sapling is full, or the player is no longer there.</summary>
    internal void Work(float dt) {
        var player = world.S.Actor;
        if (player.PourAttempt == 0) return;
        var into = player.PourTarget != 0 ? world.Find(player.PourTarget) : null;
        if (SelectedBucket is not string bucket || world.Occupied || world.S.Sheltered != 0 || player.PourTarget != 0 && (into == null || !Waters(into))
            || !InReach(into, Position(player))) { Clear(player); return; }
        player.Busy = true;
        // A long step pours every whole liter it covers.
        for (player.PourClock += dt; player.PourClock >= LiterSeconds; player.PourClock -= LiterSeconds) {
            if (into != null) {
                if (!Waters(into)) break;
                world.WaterLiter(bucket, into);
                continue;
            }
            var unit = world.S.Backpack.Object(bucket);
            if (Vessels.LiquidIn(unit) is not string liquid) break;
            bucket = world.SetFill(world.S.Backpack, bucket, liquid, Vessels.LitersIn(unit) - 1) ?? bucket;
        }
    }

    public void Cancel(int attempt) {
        if (attempt <= 0 || world.Forwarded(Verb.CancelPour, count: attempt)) return;
        if (world.S.Actor.PourAttempt == attempt) Clear(world.S.Actor);
    }

    internal static void Clear(PlayerState player) {
        player.PourAttempt = player.PourTarget = player.PouringTile = 0;
        player.PourClock = 0;
    }

    /// <summary>The ground spot a player pours onto, or the tile they began on while pouring into a thing.</summary>
    internal static Vector2 Position(PlayerState player) {
        int index = player.PouringTile - 1;
        return new Vector2(index % Terrain.Size, index / Terrain.Size);
    }

    internal void Reset() {
        foreach (var player in world.Players) Clear(player);
        foreach (var player in world.S.Absent.Values) Clear(player);
    }
}
