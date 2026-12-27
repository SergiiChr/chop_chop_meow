using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Sets and lifts Nettle fish nets from a rowboat in safe sea water.</summary>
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
        if (!SchoolWater(position)) {
            world.Say("Set the Nettle fish net inside a sea fish school.");
            return false;
        }
        if (At(position)) return false;
        if (world.SelectedItem != Item) { world.Say("Equip a Nettle fish net first."); return false; }
        var bag = world.S.Backpack;
        int slot = world.InHand == "" ? world.HotbarStack(world.ActiveHotbar) : -1;
        if (slot >= 0 && (bag.Layout[slot].Free == 0 || bag.SparesOnly)) return false;
        int previousSlot = bag.PreferredSlot;
        bag.PreferredSlot = slot;
        try { if (bag.Remove(Item, 1) == 0) return false; } finally { bag.PreferredSlot = previousSlot; }
        var net = SetInSea(position);
        world.S.Actor.FishNetHandling = StartHandling(net, world.S.Actor.BoatId, collecting: false, caught: 0);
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
        LiftFromSea(index, world.S.Backpack, world.S.Backpack, caught);
        world.S.Actor.FishNetHandling = StartHandling(net, world.S.Actor.BoatId, collecting: true, caught);
        if (caught > 0) world.Got(FishingRod.RawFish);
        world.Say(caught > 0 ? $"Brought in {caught} Raw fish and the Nettle fish net." : "Brought in the Nettle fish net with no fish.");
        return true;
    }

    private FishNetHandling StartHandling(FishNet net, int boat, bool collecting, int caught) =>
        new(net.Id, boat, net.X, net.Y, world.Time, collecting, caught);

    internal FishNetHandling? Handling(PlayerState player) =>
        player.FishNetHandling is { } handling && handling.IsActive(player, world.Time)
        && world.Find(handling.BoatId)?.Boat is { Overturned: false } ? handling : null;

    internal FishNetHandling? Handling(BoatFishingTrip trip) =>
        trip.FishNetHandling is { } handling && handling.IsActive(world.Time) ? handling : null;

    internal void Tick() {
        var player = world.S.Actor;
        if (player.FishNetHandling.HasValue && Handling(player) == null) player.FishNetHandling = null;
    }

    private bool CanHandle(Vector2 position) {
        var player = world.S.Actor;
        var boat = world.Find(player.BoatId);
        string? refusal = player.BoatStep != BoatStep.None || world.Downed || world.Caves.Underground || player.SurfaceCrossing.Crossing != null
            ? OnSea : Refusal(boat, world.Player, position);
        if (refusal != null) world.Say(refusal);
        return refusal == null;
    }

    private const string OnSea = "Use a Nettle fish net from a boat on the sea.";

    private string? Refusal(Thing? boat, Vector2 seat, Vector2 position) {
        if (boat?.Boat is not { Overturned: false, LaunchLeft: <= 0 } || world.FishSchools.WaterAt(boat.Pos) != FishingWater.Sea) return OnSea;
        if (OffshoreWater.IsDangerous(boat.Pos, BoatHullPlan.RoughWaterLimit) ||
            OffshoreWater.IsDangerous(position, BoatHullPlan.RoughWaterLimit)) return "The water is too rough to handle a Nettle fish net.";
        return seat.DistanceSquaredTo(position) > Reach * Reach ? "Row closer." : null;
    }

    internal bool SchoolWater(Vector2 position) =>
        world.FishSchools.WaterAt(position) == FishingWater.Sea && world.FishSchools.SchoolAt(FishingWater.Sea, position) != null;

    internal FishNet? Find(int id) {
        foreach (var net in world.S.FishNets) if (net.Id == id) return net;
        return null;
    }

    internal bool At(Vector2 position) {
        foreach (var net in world.S.FishNets) if (net.Position == position) return true;
        return false;
    }

    private FishNet SetInSea(Vector2 position) {
        var net = new FishNet(world.S.NextId++, position.X, position.Y, world.Time + world.Data.HourSeconds);
        world.S.FishNets.Add(net);
        return net;
    }

    private void LiftFromSea(int index, Inventory nets, Inventory fish, int caught) {
        int id = world.S.FishNets[index].Id;
        nets.Add(Item, 1);
        if (caught > 0) fish.Add(FishingRod.RawFish, caught);
        world.S.FishNets.RemoveAt(index);
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (boat.Boat!.FishingNet == id) boat.Boat.FishingNet = 0;
    }

    internal FishNetHandling? Set(Worker worker, Thing boat, Vector2 position) {
        if (Refusal(boat, worker.Pos, position) != null || !SchoolWater(position) || At(position) ||
            worker.ToolSlot.Remove(Item, 1) != 1) return null;
        return StartHandling(SetInSea(position), boat.Id, collecting: false, caught: 0);
    }

    internal FishNetHandling? Retrieve(Worker worker, Thing boat, int id) {
        int index = world.S.FishNets.FindIndex(net => net.Id == id);
        if (index < 0) return null;
        var net = world.S.FishNets[index];
        int caught = Catch(net);
        if (Refusal(boat, worker.Pos, net.Position) != null || !Ready(net) ||
            worker.ToolSlot.Room(Item) < 1 || worker.Bag.Room(FishingRod.RawFish) < caught) return null;
        LiftFromSea(index, worker.ToolSlot, worker.Bag, caught);
        return StartHandling(net, boat.Id, collecting: true, caught);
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
