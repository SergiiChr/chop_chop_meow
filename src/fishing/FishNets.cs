using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Sets and lifts Nettle fish nets from a seated player in safe sea water.</summary>
public sealed class FishNets(World world) {
    public const string Item = "nettle_fish_net";
    private const float Reach = 4;
    internal const int CatchSize = 4;

    public ListView<FishNet> Deployed => new(world.S.FishNets);
    public bool Ready(FishNet net) => world.Time >= net.ReadyAt;
    /// <summary>The Raw fish in the net so far. The catch grows evenly until the net is ready.</summary>
    public int Catch(FishNet net) =>
        Mathf.Clamp((int)(CatchSize * (1 - (net.ReadyAt - world.Time) / world.Data.HourSeconds)), 0, CatchSize);

    public bool Set(Vector2 position) {
        if (!position.IsFinite()) return false;
        if (world.Forwarded(Verb.SetFishNet, at: position)) return true;
        if (!CanHandle(position)) return false;
        if (world.FishSchools.WaterAt(position) != FishingWater.Sea || world.FishSchools.SchoolAt(FishingWater.Sea, position) == null) {
            world.Say("Set the Nettle fish net inside a sea fish school.");
            return false;
        }
        if (world.S.FishNets.Exists(net => net.Position == position)) return false;
        if (world.SelectedItem != Item) { world.Say("Equip a Nettle fish net first."); return false; }
        var bag = world.S.Backpack;
        int slot = world.InHand == "" ? world.HotbarStack(world.ActiveHotbar) : -1;
        if (slot >= 0 && (bag.Layout[slot].Free == 0 || bag.SparesOnly)) return false;
        int previousSlot = bag.PreferredSlot;
        bag.PreferredSlot = slot;
        try { if (bag.Remove(Item, 1) == 0) return false; } finally { bag.PreferredSlot = previousSlot; }
        var net = new FishNet(world.S.NextId++, position.X, position.Y, world.Time + world.Data.HourSeconds);
        world.S.FishNets.Add(net);
        StartHandling(net, collecting: false, caught: 0);
        world.Say("Nettle fish net set. It is full when the float turns green.");
        return true;
    }

    public bool Retrieve(int id) {
        if (world.Forwarded(Verb.RetrieveFishNet, target: id)) return true;
        int index = world.S.FishNets.FindIndex(net => net.Id == id);
        if (index < 0) return false;
        var net = world.S.FishNets[index];
        if (!CanHandle(net.Position)) return false;
        int caught = Catch(net);
        var haul = new Dictionary<string, int> { [Item] = 1 };
        if (caught > 0) haul[FishingRod.RawFish] = caught;
        if (!world.S.Backpack.Fits(haul)) { world.Say("Make room for the Nettle fish net and its catch."); return false; }
        foreach (var (item, count) in haul) world.S.Backpack.Add(item, count);
        world.S.FishNets.RemoveAt(index);
        StartHandling(net, collecting: true, caught);
        if (caught > 0) world.Got(FishingRod.RawFish);
        world.Say(caught > 0 ? $"Brought in {caught} Raw fish and the Nettle fish net." : "Brought in the Nettle fish net with no fish.");
        return true;
    }

    private void StartHandling(FishNet net, bool collecting, int caught) {
        var player = world.S.Actor;
        var at = net.Position;
        player.FishNetHandling = new(net.Id, player.BoatId, at.X, at.Y, world.Time, collecting, caught);
    }

    internal FishNetHandling? Handling(PlayerState player) =>
        player.FishNetHandling is { } handling && handling.IsActive(player, world.Time)
        && world.Find(handling.BoatId)?.Boat is { Overturned: false } ? handling : null;

    internal void Tick() {
        var player = world.S.Actor;
        if (player.FishNetHandling.HasValue && Handling(player) == null) player.FishNetHandling = null;
    }

    private bool CanHandle(Vector2 position) {
        var player = world.S.Actor;
        var boat = world.Find(player.BoatId);
        if (boat?.Boat is not { Overturned: false, LaunchLeft: <= 0 } || player.BoatStep != BoatStep.None
            || world.Downed || world.Caves.Underground || player.SurfaceCrossing.Crossing != null
            || world.FishSchools.WaterAt(boat.Pos) != FishingWater.Sea) {
            world.Say("Use a Nettle fish net from a boat on the sea.");
            return false;
        }
        if (OffshoreWater.IsDangerous(boat.Pos, BoatHullPlan.RoughWaterLimit) ||
            OffshoreWater.IsDangerous(position, BoatHullPlan.RoughWaterLimit)) {
            world.Say("The water is too rough to handle a Nettle fish net.");
            return false;
        }
        if (world.Player.DistanceSquaredTo(position) > Reach * Reach) {
            world.Say("Row closer.");
            return false;
        }
        return true;
    }

    internal static bool Valid(List<FishNet>? nets, int nextId) {
        if (nets == null) return false;
        var ids = new HashSet<int>();
        var positions = new HashSet<Vector2>();
        foreach (var net in nets)
            if (net.Id <= 0 || net.Id >= nextId || !ids.Add(net.Id) ||
                !(float.IsFinite(net.ReadyAt) && net.ReadyAt > 0) ||
                !net.Position.IsFinite() || !positions.Add(net.Position) ||
                !Beach.Covered(net.Position, 1) ||
                OffshoreWater.IsDangerous(net.Position, BoatHullPlan.RoughWaterLimit)) return false;
        return true;
    }
}
