using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Liquids a station holds, in liters: poured in from vessels, which stay with whoever carried them, emptier,
/// and taken out only into vessels with room for them.
/// </summary>
public sealed partial class World {
    /// <summary>
    /// Sets a container's fill in its cell: the object a key finds, or one unit of a plain empty container, which becomes an
    /// object in its own cell, or in a free one when it came from a stack; emptied, it turns back into a plain container.
    /// Returns the item it is now, or null when no cell had room.
    /// </summary>
    /// <param name="cell">
    /// The cell whose unit of a plain container fills, or -1 for any: a unit from a stack becomes the object in that
    /// cell, and the rest of the stack moves to others.
    /// </param>
    internal string? SetFill(Inventory box, string item, string liquid, int liters, int cell = -1) {
        string container = Item.KindOf(item);
        if (box.Object(item) is { } unit) {
            unit.Contents!.Clear();
            if (liters <= 0) {
                if (box.Unpack(item)) emptied.Add(unit);
                return container;
            }
            unit.Contents.Add(liquid, liters);
            return item;
        }
        if (liters <= 0) return item;
        int capacity = Data.CapacityOf(container, liquid)!.Value;
        var filled = Reused(container, capacity) ?? Vessels.Holding(container, S.NextId++, capacity, liquid, 0);
        filled.Contents!.Add(liquid, liters);
        if (box.FillOne(container, filled, cell)) return filled.Key;
        filled.Contents.Clear();
        emptied.Add(filled);
        return null;
    }

    /// <summary>
    /// Vessels emptied since the world loaded, which nothing holds any more: filling one again reuses it, number and all, so a
    /// bottle going round the lake and the cooking table makes nothing new once each has been filled.
    /// </summary>
    private readonly List<Item> emptied = new();

    /// <summary>The emptied vessel of this kind and capacity put aside last, to fill again, or null.</summary>
    private Item? Reused(string container, int capacity) {
        for (int i = emptied.Count - 1; i >= 0; i--) {
            var unit = emptied[i];
            if (unit.Kind != container || unit.Contents!.Capacity != capacity) continue;
            emptied.RemoveAt(i);
            return unit;
        }
        return null;
    }

    /// <summary>A full vessel standing for any of its kind, kept to ask where one would go without making a new one; it lies in no box.</summary>
    internal Item FullVessel(VesselDef v) => FullVessel(v.Empty, v.Liquid)!;
    /// <summary>A full container of a liquid, kept as <see cref="FullVessel(VesselDef)"/> is, or null when the container cannot hold that liquid.</summary>
    internal Item? FullVessel(string container, string liquid) {
        if (fullVessels.TryGetValue((container, liquid), out var full)) return full;
        if (Data.CapacityOf(container, liquid) is not int capacity) return null;
        return fullVessels[(container, liquid)] = Vessels.Holding(container, 0, capacity, liquid, capacity);
    }
    private readonly Dictionary<(string, string), Item> fullVessels = new();

    /// <summary>Whether a cell holds a container like this one: of its kind, holding as many liters of the same liquid, and free to take.</summary>
    private static bool Alike(Inventory.Slot slot, string container, string liquid, int liters) =>
        slot.Free > 0 && Vessels.Holds(slot, container, liquid, liters);

    /// <summary>The free units of an item a load can take together: for a container holding a liquid, every one like it in the box, as one stack of them was.</summary>
    /// <param name="unit">The object the item's key finds in the box.</param>
    internal static int FreeLike(Inventory box, string item, Item? unit) {
        if (Holding(unit) is not var (container, liquid)) return box.Free(item);
        int liters = Vessels.LitersIn(unit), count = 0;
        foreach (var slot in box.Layout) if (Alike(slot, container, liquid, liters)) count++;
        return count;
    }

    /// <summary>Moves up to <paramref name="count"/> of an item, and for a container holding a liquid the ones like it in the box after it, as one stack of them moved.</summary>
    internal int TransferLike(Inventory from, Inventory to, string item, int count, bool automated) {
        var unit = from.Object(item);
        if (Holding(unit) is not var (container, liquid)) return from.TransferTo(to, item, count, automated);
        int liters = Vessels.LitersIn(unit), moved = from.TransferTo(to, item, 1, automated);
        if (moved == 0) return 0;
        alike.Clear();
        foreach (var slot in from.Layout) if (Alike(slot, container, liquid, liters)) alike.Add(slot.Item);
        foreach (string other in alike) if (moved < count) moved += from.TransferTo(to, other, 1, automated);
        return moved;
    }
    private readonly List<string> alike = new();

    /// <summary>Whether an item in a box is food: food itself, or a vessel holding a liquid eaten from it, such as a bottle of jam.</summary>
    internal bool IsFood(Inventory box, string item) => IsFood(item, box.Object(item));
    /// <summary>Whether an item is food: food itself, or a vessel whose object holds a liquid eaten from it.</summary>
    /// <param name="unit">The object the item's key finds in the box it comes from.</param>
    internal bool IsFood(string item, Item? unit) => Data.IsFood(item) || FoodVessel(item, unit);
    /// <summary>Whether an object is a vessel holding a liquid eaten from it, such as a bottle of jam.</summary>
    private bool FoodVessel(string item, Item? unit) => Vessels.LiquidIn(unit) is string liquid && Data.VesselOf(item, liquid)?.Hunger > 0;

    /// <summary>
    /// Whether a double click eats or drinks an item from a box, as <see cref="Consume(Inventory, string)"/> does: food or
    /// drink, or a liquid that is, lying loose or held in a bottle, bucket or barrel.
    /// Raw food counts too, and says it needs cooking first, as it does in the backpack.
    /// </summary>
    public bool Edible(Inventory box, string item) {
        if (box.Free(item) <= 0) return false;
        if (Data.IsConsumable(item)) return true;
        var v = Data.VesselFor(item) ?? (Vessels.LiquidIn(box.Object(item)) is string liquid ? LiterFrom(item, liquid) : null);
        return v != null && (v.Hunger > 0 || v.Thirst > 0);
    }
    /// <summary>The vessel whose <see cref="VesselDef.Hunger"/> and <see cref="VesselDef.Thirst"/> a liter from a container gives: a barrel's liter gives what the liquid's own vessel does.</summary>
    private VesselDef? LiterFrom(string container, string liquid) => Barrel.Is(container) ? Data.VesselFor(liquid) : Data.VesselOf(container, liquid);

    /// <summary>Spends items, leaving each refillable vessel empty in its cell.</summary>
    internal int SpendContents(Inventory box, string item, int count) {
        if (box.Object(item) is not { Contents: not null } vessel || Data.VesselOf(item) == null) return box.Remove(item, count);
        return SetFill(box, item, Vessels.LiquidIn(vessel)!, 0) != null ? 1 : 0;
    }

    /// <summary>
    /// Pours what one vessel from a box holds into another box, or into the roof barrel of the cabin <paramref name="into"/>, while room and <paramref name="liters"/> last.
    /// The vessel stays in its cell, emptier. Returns the liters poured.
    /// </summary>
    private int PourVessel(Inventory from, string item, Inventory to, VesselDef v, int liters, Thing? into = null) {
        bool roof = into?.Kind == ThingKind.Hut;
        int held = Vessels.LitersIn(from.Object(item)), pour = Math.Min(held, Math.Min(liters, roof ? Barrels.Room(into!) : to.Room(v.Liquid)));
        if (pour <= 0 || from.Free(item) == 0 || SetFill(from, item, v.Liquid, held - pour) == null) return 0;
        if (roof) Barrels.AddWater(into!, pour);
        else to.Add(v.Liquid, pour);
        return pour;
    }

    /// <summary>
    /// The liters a barrel from a box pours into the bottle or bucket in a cell it is dropped on: what the barrel holds, as far as
    /// the vessel there takes that liquid and has room for it, and the thing <paramref name="into"/> that owns the cell holds
    /// it filled, unlike a tool station; 0 when it fills nothing there.
    /// Whether another player holds either is for the move to say.
    /// </summary>
    public int BarrelFill(Inventory from, string barrel, Inventory to, int cell, Thing? into) {
        if (!Barrel.Is(barrel) || Vessels.LiquidIn(from.Object(barrel)) is not string liquid) return 0;
        if ((uint)cell >= (uint)to.Layout.Count) return 0;
        var slot = to.Layout[cell];
        if (Data.VesselOf(slot.Item, liquid) is not VesselDef v) return 0;
        if (into != null && to == into.Inventory && FullVessel(v) is var full && !Holds(into, full.Key, full)) return 0;
        int held = Item.IsKey(slot.Item) ? Vessels.LitersOf(slot, v.Empty, liquid) : 0;
        return held < 0 ? 0 : Math.Min(Vessels.LitersIn(from.Object(barrel)), v.Capacity - held);
    }

    /// <summary>Fills the bottle or bucket in a cell from a barrel, as <see cref="BarrelFill"/> says; the barrel stays in its cell, emptier. Returns the liters poured.</summary>
    private int FillFromBarrel(Inventory from, string barrel, Inventory to, int cell, Thing? into) {
        int pour = BarrelFill(from, barrel, to, cell, into);
        if (pour == 0) return 0;
        string vessel = to.Layout[cell].Item, liquid = Vessels.LiquidIn(from.Object(barrel))!;
        if (SetFill(to, vessel, liquid, Vessels.LitersIn(to.Object(vessel)) + pour, cell) == null) return 0;
        SetFill(from, barrel, liquid, Vessels.LitersIn(from.Object(barrel)) - pour);
        Got(liquid);
        return pour;
    }

    /// <summary>A box's vessels holding a liquid, least full first, into <paramref name="found"/>.</summary>
    private static void HoldersOf(Inventory box, VesselDef v, List<(string Item, int Liters)> found) {
        found.Clear();
        foreach (var slot in box.Layout)
            if (slot.Free > 0 && Vessels.LitersOf(slot, v.Empty, v.Liquid) is > 0 and int liters) found.Add((slot.Item, liters));
        found.Sort(LeastFull);
    }
    private static readonly Comparer<(string Item, int Liters)> LeastFull = Comparer<(string Item, int Liters)>.Create((a, b) => a.Liters.CompareTo(b.Liters));
    private readonly List<(string Item, int Liters)> holders = new();

    /// <summary>Pours up to <paramref name="liters"/> of a liquid from one box's vessels into another, least full first so part-drunk ones empty; returns the liters poured.</summary>
    private int PourLiters(Inventory from, Inventory to, VesselDef v, int liters) {
        int poured = 0;
        HoldersOf(from, v, holders);
        foreach (var (item, held) in holders) {
            if (poured >= liters || to.Room(v.Liquid) == 0) break;
            int pour = Math.Min(Math.Min(held, liters - poured), to.Room(v.Liquid));
            if (SetFill(from, item, v.Liquid, held - pour) == null) break;
            to.Add(v.Liquid, pour); poured += pour;
        }
        return poured;
    }

    /// <summary>Fills one box's vessels with up to <paramref name="liters"/> of the liquid another holds, fullest first so they fill up, then empty ones; returns the liters filled.</summary>
    private int Fill(Inventory from, Inventory to, VesselDef v, int liters) {
        int filled = 0;
        HoldersOf(to, v, holders);
        for (int i = holders.Count - 1; i >= 0 && filled < liters && from.Free(v.Liquid) > 0; i--) {
            var (item, held) = holders[i];
            int add = Math.Min(Math.Min(v.Capacity - held, liters - filled), from.Free(v.Liquid));
            if (add <= 0 || SetFill(to, item, v.Liquid, held + add) == null) continue;
            from.Remove(v.Liquid, add); filled += add;
        }
        while (filled < liters && from.Free(v.Liquid) > 0 && to.Free(v.Empty) > 0) {
            int add = Math.Min(Math.Min(v.Capacity, liters - filled), from.Free(v.Liquid));
            if (SetFill(to, v.Empty, v.Liquid, add) == null) break;
            from.Remove(v.Liquid, add); filled += add;
        }
        return filled;
    }

    /// <summary>The liters of a liquid a box's vessels have room for.</summary>
    internal int VesselRoom(Inventory box, VesselDef v) {
        int room = box.RoomForFilled(v.Empty) * v.Capacity;
        HoldersOf(box, v, holders);
        foreach (var (_, held) in holders) room += v.Capacity - held;
        return room;
    }

    /// <summary>
    /// The vessel whose liquid an item pours into a box, or null: the item holds some, and the box is a station's input slots
    /// and its recipe takes that liquid, a barrel that holds it, or a cabin whose roof barrel takes it.
    /// </summary>
    /// <param name="unit">The object the item's key finds in the box it comes from.</param>
    internal VesselDef? PoursInto(Thing? t, Inventory to, string item, Item? unit) =>
        t != null && Vessels.LiquidIn(unit) is string liquid && Data.VesselOf(item, liquid) is VesselDef v
        && (t.Kind == ThingKind.Hut && to == t.Inventory ? Barrels.FillsRoof(t, item, liquid) : TakesLiquid(t, to, v.Liquid)) ? v : null;

    private bool TakesLiquid(Thing t, Inventory to, string liquid) =>
        to == t.SteamPress?.Supplies ? liquid == Water.Liquid
        : to != t.Inventory ? false
        : t.Kind == ThingKind.Barrel ? Barrels.CanHold(t, liquid)
        : t.Kind == ThingKind.Tunnel ? liquid == Water.Liquid && Tunnel.Need(t, liquid) > 0
        : t.Kind == ThingKind.Farm || TreePlanting.NeedsWater(t) ? liquid == Water.Liquid : Pending(t, liquid);

    /// <summary>
    /// Moves items between two boxes, by hand or by a worker; <paramref name="quantity"/> counts liters of a liquid and vessels of anything else.
    /// Every move of a liquid goes through here.
    /// A liquid fills vessels in the box it goes to, unless that box is a station that takes it: there it comes as it is, or poured from the vessels that hold it.
    /// A vessel dropped into a station that takes its liquid pours what it holds there and stays behind, emptier.
    /// </summary>
    /// <param name="into">The thing that owns <paramref name="to"/>, or null for the backpack or a worker's bag.</param>
    /// <param name="room">Most units, or liters of a liquid, that may land in <paramref name="to"/>, such as what a station's input slot has left.</param>
    private int Carry(Inventory from, Inventory to, Thing? into, string item, int quantity, int room = int.MaxValue) =>
        into?.Kind == ThingKind.Tunnel && to == into.Inventory
            ? CarryTunnelSupplies(into, from, item, quantity, room)
            : CarryItems(from, to, into, item, quantity, room);

    /// <summary>Hands over solid lining materials or pours water from the selected vessels while the tunnel still needs it.</summary>
    internal int CarryTunnelSupplies(Thing site, Inventory from, string item, int count, int room = int.MaxValue) {
        string supply = PoursInto(site, site.Inventory, item, from.Object(item))?.Liquid ?? item;
        int need = Math.Min(room, Tunnel.Need(site, supply));
        if (count <= 0 || need <= 0) return 0;
        int moved = CarryItems(from, site.Inventory, site, item, count, need);
        if (moved > 0) Tunnel.CheckSupplies(site);
        return moved;
    }

    private int CarryItems(Inventory from, Inventory to, Thing? into, string item, int quantity, int room) {
        if (into?.Kind == ThingKind.Farm && to == into.Inventory)
            room = Math.Min(room, item == Water.Liquid || Barrels.CanPourWater(Data, item, from.Object(item)) ? Farms.WaterRoom(into) : to.SlotRoom(item));
        if (into?.Kind == ThingKind.Packer && to == into.Inventory) room = Math.Min(room, PackingRoom(into, item));
        if (into?.SteamPress is { } press && to == press.Supplies) {
            if (from == to || SteamPresses.SupplyItem(item, from.Object(item)) is not string supply) return 0;
            press.StackSupplies();
            room = Math.Min(room, to.SlotRoom(supply));
            if (room <= 0) return 0;
        }
        // Each of a station's slots holds one stack, its output slot too; a vessel pours into the stack of its liquid.
        if (into != null && IsStation(into.Kind) && to == into.Inventory) room = Math.Min(room, to.SlotRoom(PoursInto(into, to, item, from.Object(item))?.Liquid ?? item));
        if (Data.VesselFor(item) != null) {
            bool takes = into != null && TakesLiquid(into, to, item);
            if (takes && from[item] > 0) return from.TransferTo(to, item, Math.Min(quantity, room));
            int moved = 0;
            foreach (var vessel in Data.Vessels) {
                if (vessel.Liquid != item) continue;
                moved += takes ? PourLiters(from, to, vessel, Math.Min(quantity, room) - moved) : Fill(from, to, vessel, quantity - moved);
                if (moved >= quantity || takes && moved >= room) break;
            }
            if (!takes && moved > 0) Got(item);
            return moved;
        }
        // Several vessels alike, as a Ctrl move takes them, pour or move together, as one stack of them did.
        if (PoursInto(into, to, item, from.Object(item)) is VesselDef poured) {
            int vessels = PourAlike(from, item, to, into, poured, quantity, room);
            // A roof barrel that takes nothing is full, or it or the vessel is held by another player.
            if (vessels == 0 && into?.Kind == ThingKind.Hut) {
                bool full = Barrel.In(into.Inventory) is string mounted && into.Inventory.Free(mounted) > 0 && Barrels.Room(into) == 0;
                Say(full ? "The roof barrel is full." : HeldByAnother);
            }
            return vessels;
        }
        return TransferLike(from, to, item, Math.Min(quantity, room), automated: false);
    }

    /// <summary>Pours one liter of water from a vessel in the backpack into a farm plot or planted sapling, as a drop on its water slot does.</summary>
    internal void WaterLiter(string vessel, Thing into) {
        if (Carry(S.Backpack, into.Inventory, into, vessel, 1, room: 1) > 0) AfterTransfer(into, into.Inventory);
    }

    /// <summary>Pours a vessel and up to <paramref name="vessels"/> less one like it from a box into another while <paramref name="liters"/> last; returns how many poured.</summary>
    /// <param name="into">The thing that owns <paramref name="to"/>: a cabin takes the water into its roof barrel.</param>
    private int PourAlike(Inventory from, string item, Inventory to, Thing? into, VesselDef v, int vessels, int liters) {
        var unit = from.Object(item);
        if (Holding(unit) is not var (container, liquid)) return 0;
        int held = Vessels.LitersIn(unit), poured = 0;
        alike.Clear();
        alike.Add(item);
        foreach (var slot in from.Layout) if (slot.Item != item && Alike(slot, container, liquid, held)) alike.Add(slot.Item);
        foreach (string vessel in alike) {
            if (poured >= vessels || liters <= 0) break;
            int put = PourVessel(from, vessel, to, v, liters, into);
            if (put == 0) break;
            liters -= put;
            poured++;
        }
        return poured;
    }

    /// <summary>Why a liquid cannot leave a box for the backpack or another box now, or null: it goes only into vessels there with room for it.</summary>
    public string? FillBlock(Inventory from, Inventory to, string item, Thing? target = null) =>
        Data.VesselFor(item) is VesselDef v && from[item] > 0 && (target == null || !TakesLiquid(target, to, item))
        && LiquidVesselRoom(to, item) == 0 ? NeedVessel(v) : null;

    private int LiquidVesselRoom(Inventory to, string liquid) {
        int room = 0;
        foreach (var vessel in Data.Vessels) if (vessel.Liquid == liquid) room += VesselRoom(to, vessel);
        return room;
    }

    /// <summary>The refusal when a vessel's liquid has nowhere to go, such as "You need an empty water vessel."</summary>
    private string NeedVessel(VesselDef v) => $"You need an empty {Lower(Data.Name(v.Liquid))} vessel.";

    /// <summary>Why the backpack's vessels cannot take every liquid a box holds, or null.</summary>
    private string? NoVesselRoom(Dictionary<string, int> goods) {
        foreach (var v in Data.Vessels) if (goods.GetValueOrDefault(v.Liquid) > LiquidVesselRoom(S.Backpack, v.Liquid)) return NeedVessel(v);
        return null;
    }

    /// <summary>How many of a recipe input the backpack holds: a liquid counts the liters in its vessels.</summary>
    public int Carried(string input) {
        if (Data.VesselFor(input) == null) return S.Backpack[input];
        int liters = 0;
        foreach (var slot in S.Backpack.Layout) if (slot.Units is [{ Contents: not null } unit] && Vessels.LiquidIn(unit) == input && Data.VesselOf(unit.Kind) != null) liters += Vessels.LitersIn(unit);
        return liters;
    }

    /// <summary>Whether the backpack holds a batch's inputs, a liquid in its vessels.</summary>
    public bool CarriesBatch(Dictionary<string, int> cost) {
        foreach (var (item, needed) in cost) if (Carried(item) < needed) return false;
        return true;
    }

    /// <summary>Fills the backpack's vessels from every liquid a box holds; what finds no room is spilled, and said, such as " 2L of water spilled."</summary>
    internal string PourOut(Inventory box) {
        string spilled = "";
        foreach (var v in Data.Vessels) {
            if (box[v.Liquid] == 0) continue;
            Carry(box, S.Backpack, null, v.Liquid, box[v.Liquid]);
            if (box.Remove(v.Liquid, box[v.Liquid]) is > 0 and int lost) spilled += $" {lost}L of {Lower(Data.Name(v.Liquid))} spilled.";
        }
        return spilled;
    }

    /// <summary>The nearest storage with vessels that hold a liquid, fullest first, and that fill; or null.</summary>
    internal (string Item, Thing Source)? LiquidSource(VesselDef v, Vector2 from) => NearestFill(v, v.Capacity, 1, from);
    /// <summary>
    /// The first of a vessel's fills, from <paramref name="first"/> liters toward <paramref name="last"/>, that any storage or station gives out, and the nearest place that does.
    /// Tool stations can be preferred when a hauler needs an empty vessel.
    /// One pass over them, where <see cref="SourceFor"/> would take one for each fill.
    /// </summary>
    internal (string Item, Thing Source)? NearestFill(VesselDef v, int first, int last, Vector2 origin, bool preferToolStations = false) {
        int step = last >= first ? 1 : -1, ranks = Math.Abs(last - first), rank = ranks + 1;
        Thing? best = null; string? bestItem = null; float nearest = 0;
        if (preferToolStations) {
            Nearer(ThingKind.Toolstation, false);
            if (best != null && bestItem != null) return (bestItem, best);
        }
        foreach (var kind in Stores) Nearer(kind, false);
        foreach (var kind in stationKinds) Nearer(kind, true);
        return best == null || bestItem == null ? null : (bestItem, best);

        void Nearer(ThingKind kind, bool station) {
            foreach (var t in S.Things.Of(kind))
                foreach (var (item, _) in t.Inventory.Items) {
                    if (t.CaveFloor != null || !Item.IsKind(item, v.Empty)) continue;
                    var unit = t.Inventory.Object(item);
                    int liters = item == v.Empty ? 0 : Vessels.LitersOf(unit, v.Empty, v.Liquid), r = (liters - first) * step;
                    if (liters < 0 || r < 0 || r > ranks || r > rank || t.Inventory.Free(item) <= 0 || !t.Inventory.AllowsWithdrawal(item, unit) || station && Pending(t, item)) continue;
                    float distance = t.Pos.DistanceSquaredTo(origin);
                    if (r < rank || distance < nearest) { best = t; bestItem = item; rank = r; nearest = distance; }
                }
        }
    }

    /// <summary>Whether a vessel from <paramref name="box"/> can take more of a station's output or leftover liquid there.</summary>
    internal bool CanDrain(Thing place, Inventory box, string item, string liquid) {
        if (!IsStation(place.Kind) || place.Inventory.Free(liquid) == 0 || !place.Inventory.AllowsWithdrawal(liquid) || Pending(place, liquid)) return false;
        foreach (var vessel in Data.Vessels)
            if (vessel.Liquid == liquid && Vessels.LitersOf(box, item, vessel.Empty, vessel.Liquid) is >= 0 and int held && held < vessel.Capacity) return true;
        return false;
    }

    /// <summary>How many liters the station needs for its current recipe.</summary>
    internal int LiquidInputRoom(Thing place, string liquid) =>
        IsStation(place.Kind) && BatchCost(place).ContainsKey(liquid) && Pending(place, liquid) ? place.Inventory.SlotRoom(liquid) : 0;

    /// <summary>Fills the vessels a hauler brought to a station, then sends them to the assigned station or to storage for an output carry.</summary>
    private bool FillHaulVessels(Worker w, Thing? source, string item, float dt) {
        if (w.DrainingLiquid is not string liquid) return false;
        bool suppliesCanning = w.CanningHaulTarget != 0;
        var place = suppliesCanning ? Find(w.CanningHaulTarget) : source;
        if (source == null || place == null || !CanDrain(source, w.Bag, item, liquid) || suppliesCanning && !HasDuty(w, place.Id, JobKind.Haul)) {
            w.DrainingLiquid = null;
            return false;
        }
        // For an input carry, the bucket only takes what the assigned station has room for.
        int liters = suppliesCanning ? LiquidInputRoom(place, liquid) : source.Inventory.Free(liquid);
        if (liters <= 0) { w.DrainingLiquid = null; return false; }
        w.Status = Phrase("Taking ", Lower(Data.Name(liquid)), " out");
        if (Walk(w, source.Pos, dt)) {
            if (suppliesCanning) liters = RoomAfterIncomingLiquid(place, liquid, liters);
            int filled = liters > 0 ? Carry(source.Inventory, w.Bag, null, liquid, liters) : 0;
            w.DrainingLiquid = null;
            w.Destination = filled > 0 && suppliesCanning ? place.Id : 0;
        }
        return true;
    }

    /// <summary>The room left for liquid after vessels that other haulers are already bringing to this station.</summary>
    internal int RoomAfterIncomingLiquid(Thing place, string liquid, int room) {
        foreach (var w in S.Workers) {
            if (w.Destination != place.Id || w.DrainingLiquid != null) continue;
            foreach (var slot in w.Bag.Layout)
                if (slot.Units is [{ } unit] && PoursInto(place, place.Inventory, slot.Item, unit)?.Liquid == liquid) room -= Vessels.LitersIn(unit);
        }
        return Math.Max(0, room);
    }
}
