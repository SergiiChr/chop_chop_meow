using System.Collections.Generic;
using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Shows the molds above their shared pot. Refilling the pot and working the tap are separate actions.</summary>
internal sealed partial class IndustrialCokeFurnacePanel(PageTools tools, Thing furnace) : ThingPage(tools, furnace) {
    private const float CastSeconds = PourSeconds + TipSeconds;
    private bool opened;
    private ProcessRow work = null!;

    protected override Control? Producing() => null;

    protected override void Body() {
        RedrawOnChange(() => PatternId(thing));
        string mold = PatternId(thing);
        var pattern = world.CokeFurnace.Pattern(thing);
        AddChild(new RecipeBoard(kit, live, memory, panel, Redraw, thing, opened ? null : mold,
            () => PatternId(thing), SelectMold, patterns: (MoldRecipes(), Available)));
        opened = true;

        var craft = CraftButton.Create(live);
        TooltipTemplate.Set(craft, "Craft", shortcuts: [new("", "Go to tap"), TooltipTemplate.Shortcut.Note("Hold Space to pour. Release in green.")]);
        craft.Pressed += () => {
            if (PatternId(thing) == mold && CanPour()) panel.Player.OperateCokeFurnace(thing, CastingAction.Pour);
        };
        var output = pattern.HeavyPart != null ? BeamPreview(mold)
            : stationSlots.Slot(thing.Inventory, mold, false, 64, controls: StationSlots.SlotHint);
        var waste = stationSlots.Slot(thing.Inventory, Waste, false, 44, controls: StationSlots.SlotHint);
        work = new ProcessRow(live, [SteelInput(pattern.SteelBars)], $"{CastSeconds:0.#} s",
            Progress, Fuel(), StationSlots.Labelled(output, "×1"), [waste], craft: craft);
        AddChild(work);
        Pot();
        Pouring(craft);
        BagGridWithPlumbingSlot(id => world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            "Shift: stock the furnace · Ctrl: all of it", wanted: Takes);
        JobButtons();
    }

    // The board shows the cost of one mold. The pot can take a different amount on every lift.
    private Dictionary<string, RecipeDef> MoldRecipes() {
        var recipes = new Dictionary<string, RecipeDef>();
        foreach (var (item, pattern) in world.Data.Castings)
            recipes.Add(item, new RecipeDef {
                Name = world.Data.Name(item),
                Group = RecipeGroup.Materials,
                Station = thing.Kind,
                Inputs = { [SteelBar] = pattern.SteelBars },
                Output = item,
                Seconds = CastSeconds
            });
        return recipes;
    }

    private void SelectMold(string mold) {
        if (mold == PatternId(thing)) return;
        if (!MoldFree(thing)) { work.Shake(); return; }
        kit.Run(() => world.CokeFurnace.SelectMold(thing, mold));
    }

    private int Available(string item) {
        int bars = Mathf.FloorToInt(Remaining(thing, world.CokeFurnace.Pattern(thing).SteelBars));
        if (thing.Casting is { Phase: CastingPhase.Dropping } lift) bars += Mathf.Min(lift.Bars, PanSize);
        return bars + thing.Inventory.Free(item) + world.Carried(item);
    }

    private Control SteelInput(int bars) {
        var column = StationSlots.Labelled(Input(SteelBar), $"×{bars}");
        var refill = kit.HeaderButton("in", "Refill furnace", () => panel.Player.OperateCokeFurnace(thing, CastingAction.Refill),
            Style.ActionRound, "refill_furnace");
        refill.AccessibilityName = "Refill furnace";
        refill.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        column.AddChild(refill);
        column.MoveChild(refill, 0);
        live.Watch(() => world.CokeFurnace.NextAction(thing) is CastingAction.Refill or CastingAction.Pour
            && world.CokeFurnace.Blocked(thing, CastingAction.Refill) == null, available => refill.Disabled = !available);
        return column;
    }

    private FuelRow Fuel() {
        var lasts = Style.Text("", 14, Style.Ink);
        lasts.Name = "fire_remaining";
        live.Bind(lasts, text => text.Append("Fire ").Append(Mathf.CeilToInt(thing.CokeSeconds)).Append(" s\n").Append((int)CokeTime).Append(" s per Coke"));
        return new FuelRow("line_flame", Style.Ember, Input(BeehiveCokeOven.Coke, Style.SlotFuel), lasts);
    }

    private ItemSlot Input(string item, StyleBoxFlat? look = null) => stationSlots.Slot(thing.Inventory, item, true, look: look,
        takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
        put: (id, count) => world.LoadInput(thing, id, count),
        status: item == BeehiveCokeOven.Coke ? _ => $"One Coke burns for {CokeTime} s" : null, controls: StationSlots.SlotHint);

    // The finished beam rests on the tray in the world. It cannot be taken into the backpack.
    private ItemSlot BeamPreview(string mold) {
        var (slot, _) = ItemSlot.Create($"output_{mold}", 64);
        slot.Icon = Icons.Of(mold);
        slot.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        kit.LinkRecipeMap(slot, () => mold);
        ItemTooltip.SetPreview(slot, world.Data, mold, "Carried from the tray", RecipeMap.AltClickHint);
        return slot;
    }

    private void Pot() {
        var dial = new HeatDial { Level = () => thing.Heat, ShowZones = false, TooltipText = $"Steel melts at {World.Celsius(World.SteelHeat)} °C" };
        var column = dial.AddTo(Row(), live, () => World.Celsius(thing.Heat));
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var pot = Style.Text("", 15, Style.Rim);
        pot.Name = "pot_stock";
        column.AddChild(pot);
        int bars = world.CokeFurnace.Pattern(thing).SteelBars;
        live.Bind(pot, text => text.Append("Pot ").Append(Mathf.CeilToInt(Remaining(thing, bars))).Append(" / ").Append(Capacity));
        column.AddChild(Style.Text($"Heat {HeatTime} s · Melt {MeltTime} s", 14, Style.Beige));
        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "coke_furnace_status";
        column.AddChild(status);
        live.Watch(() => world.CokeFurnace.Status(thing), message => status.Text = message);
    }

    private bool CanPour() => world.CokeFurnace.NextAction(thing) == CastingAction.Pour && world.CokeFurnace.Blocked(thing, CastingAction.Pour) == null;

    private void Pouring(Button craft) {
        var gauge = new PourGauge(thing);
        AddChild(gauge);
        var hint = Style.Wrapped("Hold Space to pour. Release in green.", 14, Style.Rim);
        AddChild(hint);
        var resume = kit.Button("", () => {
            var action = world.CokeFurnace.NextAction(thing);
            if (action is CastingAction.Remelt or CastingAction.Tip) panel.Player.OperateCokeFurnace(thing, action);
        });
        resume.Name = "operate_coke_furnace";
        Style.SkinPill(resume, Style.Sage);
        AddChild(resume);
        live.Watch(() => (Ready: CanPour(), Pouring: thing.Casting?.Phase == CastingPhase.Pouring,
            Own: thing.Casting is { Worker: false, StopAt: 0 } run && run.OperatorId == world.Me.Id), state => {
                craft.Disabled = !state.Ready;
                gauge.Visible = state.Ready || state.Pouring;
                hint.Visible = state.Ready || state.Pouring && state.Own;
            });
        live.Watch(() => (Action: world.CokeFurnace.NextAction(thing),
            Blocked: thing.Casting?.Phase == CastingPhase.Tipping && world.CokeFurnace.Blocked(thing, CastingAction.Tip) != null),
            state => {
                resume.Visible = state.Action is CastingAction.Remelt or CastingAction.Tip;
                resume.Text = state.Action == CastingAction.Tip ? "Resume tipping" : "Remelt casting";
                resume.Disabled = state.Blocked;
            });
    }

    private float Progress() => thing.Casting?.Phase switch {
        CastingPhase.Pouring => thing.Progress * PourSeconds / CastSeconds,
        CastingPhase.Tipping => (PourSeconds + thing.Progress * TipSeconds) / CastSeconds,
        _ => 0
    };
}
