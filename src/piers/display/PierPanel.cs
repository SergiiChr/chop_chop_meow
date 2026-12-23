using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The Pier's supply and work stages, then the shed and its three berths.</summary>
public partial class PierPanel(PageTools tools, Thing subject) : AssemblyPage(tools, subject) {
    protected override void Body() {
        RedrawOnChange(() => (thing.PierStage, thing.BoatStage, thing.BoatBerth, world.Me.PierShed, world.Piers.LaunchBlocked(thing)));
        if (thing.PierStage == PierStage.Open) OpenPier();
        else Construction();
        JobButtons();
    }

    private void Construction() {
        if (thing.PierStage < PierStage.Supplied) {
            AddLabel("1 / 2 · Deliver materials", 16);
            Supplies(world.Data.PierMaterials);
            return;
        }
        AddLabel("2 / 2 · Build the Pier", 16);
        AddLabel("Hold right mouse with a hammer, or assign a worker.", 14, Style.Beige);
        ConstructionProgress(world.Piers.StageSeconds);
    }

    private void OpenPier() {
        AddLabel("Dry dock", 16);
        bool inside = world.Me.PierShed == thing.Id;
        void BuildBoat() => panel.Player.UsePier(thing);
        Assembly("boat", "Boat", "Boat · launches into its reserved dock", world.Data.BoatMaterials,
            [("Fit the keel and ribs", Piers.BoatSeconds(BoatStage.Keel)),
             ("Attach the hull planks", Piers.BoatSeconds(BoatStage.Planking)),
             ("Push the boat into the water", Piers.BoatSeconds(BoatStage.Launch))],
            () => (thing.BoatBerth == 0 ? -1 : (int)thing.BoatStage, thing.BoatProgress), () => thing.BoatMarked, BuildBoat, Supply,
            world.Piers.LaunchBlocked(thing) ? Piers.LaunchBlockedText : null);
        if (thing.BoatBerth == 0) SupplyBag();
        var button = AssemblyButton(inside ? "exit_building" : "build_boat", inside ? "Exit building" : "Build boat", () => {
            if (world.Me.PierShed == thing.Id) world.Piers.Leave();
            else BuildBoat();
        }, inside ? null : () => world.Piers.BoatBlock(thing));
        if (inside) button.Disabled = world.Piers.WalkingOut(world.Me);
        Docks(inside);
    }

    private void Docks(bool inside) {
        AddLabel("Docks", 16);
        var docks = Row();
        docks.AddThemeConstantOverride("separation", 10);
        var filled = Icons.Of("boat");
        var outline = Icons.Of("line_boat");
        for (int berth = 0; berth < Boats.Berths; berth++) {
            int i = berth;
            var (dock, _) = ItemSlot.Create($"berth_{i + 1}", 52);
            dock.Pressed += () => kit.Run(() => { if (world.Boats.Docked(thing, i) is Thing boat) panel.Player.BoardBoat(boat); });
            docks.AddChild(dock);
            live.Watch(() => (world.Boats.Docked(thing, i)?.Id ?? 0, thing.BoatBerth == i + 1, world.Boats.Arriving(thing, i)), value => {
                var (boat, reserved, arriving) = value;
                dock.Disabled = boat == 0 || inside || arriving;
                dock.Icon = boat != 0 && !arriving ? filled : outline;
                string status = arriving ? "Boat arriving"
                    : boat != 0 ? inside ? "Boat docked · Exit building to board" : "Boat docked · Click to board"
                    : reserved ? "Reserved for the boat in the dry dock" : "Empty";
                if (boat != 0 && reserved && !arriving) status += " · Also reserved for launch";
                dock.TooltipText = $"Dock {i + 1} · {status}";
            });
        }
    }

    /// <summary>Once the Pier is open its workers produce boats or Nothing.</summary>
    protected override Control? Producing() => thing.PierStage != PierStage.Open ? null
        : new ProduceLine(live, [new("", "Nothing", null), new("boat", "Boat", "boat")], () => thing.BoatMarked ? "boat" : "", id => kit.Run(() => world.Piers.SetBoatMark(thing, id != "")));

    private void Supplies(Dictionary<string, int> materials) {
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        row.AddThemeConstantOverride("separation", 24);
        foreach (var (item, amount) in materials) row.AddChild(SupplySlot(item, amount, 52, $"/ {amount}", Supply));
        SupplyBag();
    }

    private void Supply(string item, int units) => world.Piers.Supply(thing, item, units);

    private void SupplyBag() => BagGrid(id => world.Piers.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
        "Shift: deliver a stack · Ctrl: all the Pier needs", wanted: id => world.Piers.Need(thing, id) > 0);
}
