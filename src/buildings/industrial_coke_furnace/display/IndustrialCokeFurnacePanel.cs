using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Stocks the furnace and sends the player to refill, pour or remelt the active mold.</summary>
internal sealed partial class IndustrialCokeFurnacePanel(PageTools tools, Thing furnace) : ThingPage(tools, furnace) {
    protected override Control? Producing() => null;

    protected override void Body() {
        RedrawOnChange(() => PatternId(thing));
        string mold = PatternId(thing);
        var pattern = world.CokeFurnace.Pattern(thing);
        var moldLabel = Style.Heading(world.Data.Name(mold) + " mold · " + pattern.SteelBars + " Steel bars", 17);
        AddChild(moldLabel);
        if (world.Data.Castings.Count > 1) {
            var choices = new HFlowContainer();
            foreach (string part in world.Data.Castings.Keys) {
                if (part == mold) continue;
                var choose = kit.Button(world.Data.Name(part), () => world.CokeFurnace.SelectMold(thing, part));
                live.Watch(() => !MoldFree(thing), working => choose.Disabled = working);
                choices.AddChild(choose);
            }
            AddChild(choices);
        }
        var button = kit.Button("Refill furnace", () => panel.Player.OperateCokeFurnace(thing, world.CokeFurnace.NextAction(thing)));
        button.Name = "operate_coke_furnace";
        Style.SkinPill(button, Style.Sage);
        Control output = pattern.HeavyPart != null
            ? StationSlots.Labelled(MoldProduct(mold), "×1")
            : StationSlots.Labelled(stationSlots.Slot(thing.Inventory, mold, false, controls: StationSlots.SlotHint), "×1");
        AddChild(new ProcessRow(live, [
                StationSlots.Labelled(Input(SteelBar), "Stock"),
                StationSlots.Labelled(Input(BeehiveCokeOven.Coke), $"{CokeTime} s")
            ],
            $"Heat {HeatTime} s · Melt {MeltTime} s", Progress, null, output, [], craft: button));
        var pot = Style.Text("", 14, Style.Rim);
        pot.Name = "pot_stock";
        AddChild(pot);
        live.Bind(pot, text => text.Append("Pot ").Append(Mathf.CeilToInt(Remaining(thing, pattern.SteelBars))).Append(" / ").Append(Capacity)
            .Append("   ·   ").Append(World.Celsius(thing.Heat)).Append(" °C   ·   Fire ").Append(Mathf.CeilToInt(thing.CokeSeconds)).Append(" s"));
        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "coke_furnace_status";
        AddChild(status);
        var gauge = new PourGauge(thing);
        AddChild(gauge);
        var hint = Style.Wrapped("Hold Space to pour. Release in green.", 14, Style.Rim);
        AddChild(hint);
        var refill = kit.Button("Refill furnace", () => panel.Player.OperateCokeFurnace(thing, CastingAction.Refill));
        Style.SkinPill(refill, Style.Sage);
        AddChild(refill);
        live.Watch(() => (Ready: world.CokeFurnace.NextAction(thing) == CastingAction.Pour && world.CokeFurnace.Blocked(thing, CastingAction.Pour) == null,
            Pouring: thing.Casting?.Phase == CastingPhase.Pouring, Own: thing.Casting is { Worker: false, StopAt: 0 } run && run.OperatorId == world.Me.Id,
            CanRefill: world.CokeFurnace.Blocked(thing, CastingAction.Refill) == null),
            state => {
                gauge.Visible = state.Ready || state.Pouring;
                hint.Visible = state.Ready || state.Pouring && state.Own;
                refill.Visible = state.Ready && state.CanRefill;
            });
        var waste = new HBoxContainer();
        waste.AddChild(stationSlots.Slot(thing.Inventory, Waste, false, controls: StationSlots.SlotHint));
        waste.AddChild(Style.Text("Steel waste", 14, Style.Beige));
        AddChild(waste);
        live.Watch(() => (Action: world.CokeFurnace.NextAction(thing), Status: world.CokeFurnace.Status(thing),
            Blocked: world.CokeFurnace.Blocked(thing, world.CokeFurnace.NextAction(thing)) != null), state => {
                status.Text = state.Status;
                button.Text = state.Action switch {
                    CastingAction.Tip => "Resume tipping",
                    CastingAction.Remelt => "Remelt casting",
                    CastingAction.Pour => "Go to tap",
                    CastingAction.Refill => "Refill furnace",
                    _ => "Working"
                };
                button.Disabled = state.Action == CastingAction.None || state.Blocked;
            });
        BagGridWithPlumbingSlot(id => world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            "Shift: stock the furnace · Ctrl: all of it", wanted: Takes);
        JobButtons();
    }

    private float Progress() => thing.Casting?.Phase switch {
        CastingPhase.Heating or CastingPhase.Cooling => thing.Heat / World.SteelHeat,
        CastingPhase.Melting => thing.MeltSeconds / MeltTime,
        CastingPhase.Molten => 1,
        _ => thing.Progress
    };

    private static TextureRect MoldProduct(string item) => new() {
        Texture = Icons.Of(item),
        CustomMinimumSize = new(42, 42),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore
    };

    private ItemSlot Input(string item) => stationSlots.Slot(thing.Inventory, item, true,
        takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
        put: (id, count) => world.LoadInput(thing, id, count), controls: StationSlots.SlotHint);
}
