using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Sets and lifts shared Nettle fish nets from a seated crew member in safe sea water.</summary>
public sealed class FishNets(World world) {
    public const string Item = "nettle_fish_net";
    private const float Reach = 4;
    private const int CatchSize = 4;
    private static readonly Dictionary<string, int> Batch = new() { [Item] = 1, [FishingRod.RawFish] = CatchSize };

    public ListView<FishNet> Deployed => new(world.S.FishNets);
    public bool Ready(FishNet net) => world.Time >= net.ReadyAt;
    internal FishNet? Find(int id) {
        foreach (var net in world.S.FishNets) if (net.Id == id) return net;
        return null;
    }

    public bool Set(Vector2 position) {
        if (!position.IsFinite()) return false;
        if (world.Forwarded(Verb.SetFishNet, at: position)) return true;
        if (!CanHandle(position)) return false;
        if (At(position)) return false;
        if (world.SelectedItem != Item) { world.Say("Equip a Nettle fish net first."); return false; }
        var bag = world.S.Backpack;
        int slot = world.InHand == "" ? world.HotbarStack(world.ActiveHotbar) : -1;
        if (slot >= 0 && (bag.Layout[slot].Free == 0 || bag.SparesOnly)) return false;
        int previousSlot = bag.PreferredSlot;
        bag.PreferredSlot = slot;
        try { if (bag.Remove(Item, 1) == 0) return false; } finally { bag.PreferredSlot = previousSlot; }
        SetInSea(position);
        world.Say("Nettle fish net set. Return when the float turns green.");
        return true;
    }

    public bool Retrieve(int id) {
        if (world.Forwarded(Verb.RetrieveFishNet, target: id)) return true;
        int index = world.S.FishNets.FindIndex(net => net.Id == id);
        if (index < 0) return false;
        var net = world.S.FishNets[index];
        if (!CanHandle(net.Position)) return false;
        if (!Ready(net)) { world.Say("The Nettle fish net is still filling."); return false; }
        if (!world.S.Backpack.Fits(Batch)) { world.Say("Make room for the Nettle fish net and its catch."); return false; }
        LiftFromSea(index, world.S.Backpack, world.S.Backpack);
        world.Got(FishingRod.RawFish);
        world.Say($"Brought in {CatchSize} Raw fish and the Nettle fish net.");
        return true;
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
        if (!SchoolWater(position)) return "Use the Nettle fish net inside a sea fish school.";
        return seat.DistanceSquaredTo(position) > Reach * Reach ? "Row closer to the fish school." : null;
    }

    internal bool SchoolWater(Vector2 position) =>
        world.FishSchools.WaterAt(position) == FishingWater.Sea && FishSchools.SchoolAt(FishingWater.Sea, position) != null;

    internal bool At(Vector2 position) {
        foreach (var net in world.S.FishNets) if (net.Position == position) return true;
        return false;
    }

    private int SetInSea(Vector2 position) {
        int id = world.S.NextId++;
        world.S.FishNets.Add(new(id, position.X, position.Y, world.Time + world.Data.HourSeconds));
        return id;
    }

    private void LiftFromSea(int index, Inventory nets, Inventory fish) {
        int id = world.S.FishNets[index].Id;
        nets.Add(Item, 1);
        fish.Add(FishingRod.RawFish, CatchSize);
        world.S.FishNets.RemoveAt(index);
        foreach (var boat in world.ThingsOf(ThingKind.Boat))
            if (boat.Boat!.FishingNet == id) boat.Boat.FishingNet = 0;
    }

    internal int Set(Worker worker, Thing boat, Vector2 position) {
        if (Refusal(boat, worker.Pos, position) != null || At(position) || worker.ToolSlot.Remove(Item, 1) != 1) return 0;
        return SetInSea(position);
    }

    internal bool Retrieve(Worker worker, Thing boat, int id) {
        int index = world.S.FishNets.FindIndex(net => net.Id == id);
        if (index < 0) return false;
        var net = world.S.FishNets[index];
        if (Refusal(boat, worker.Pos, net.Position) != null || !Ready(net) ||
            worker.ToolSlot.Room(Item) < 1 || worker.Bag.Room(FishingRod.RawFish) < CatchSize) return false;
        LiftFromSea(index, worker.ToolSlot, worker.Bag);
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
                FishSchools.SchoolAt(FishingWater.Sea, net.Position) == null ||
                OffshoreWater.IsDangerous(net.Position, BoatHullPlan.RoughWaterLimit)) return false;
        return true;
    }
}
