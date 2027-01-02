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
            () => PatternId(thing), SelectMold, patterns: (MoldRecipes(), Available, Pot(pattern.SteelBars))));
        opened = true;

        var craft = CraftButton.Create(live);
        live.Watch(() => panel.Player.HoldingTap(thing) ? null : world.CokeFurnace.Status(thing), status => {
            if (status == null) { craft.TooltipText = ""; craft.Popup = null; } else TooltipTemplate.Set(craft, "Craft", status, shortcuts: [new("Hold", "Cast"), TooltipTemplate.Shortcut.Note("Release in green.")]);
        });
        craft.ButtonDown += () => {
            if (PatternId(thing) == mold) panel.Player.HoldTap(true, craft);
        };
        craft.ButtonUp += () => panel.Player.HoldTap(false, craft);
        craft.TreeExiting += () => panel.Player.HoldTap(false, craft);
        var output = pattern.HeavyPart != null ? BeamPreview(mold)
            : stationSlots.Slot(thing.Inventory, mold, false, 64, controls: StationSlots.SlotHint);
        var side = new List<Control> { stationSlots.Slot(thing.Inventory, Waste, false, 44, controls: StationSlots.SlotHint) };
        foreach (var (item, casting) in world.Data.Castings) {
            if (item == mold || casting.HeavyPart != null) continue;
            var slot = stationSlots.Slot(thing.Inventory, item, false, 44, controls: StationSlots.SlotHint);
            side.Add(slot);
            live.Watch(() => thing.Inventory[item] > 0, stocked => slot.Visible = stocked);
        }
        var fuel = new FuelRow("line_flame", Style.Ember, Input(BeehiveCokeOven.Coke, Style.SlotFuel), FuelRow.BurnTime(live, () => CokeTime, () => thing.CokeSeconds));
        work = new ProcessRow(live, [SteelInput(pattern.SteelBars)], $"Melt {MeltTime} s",
            () => thing.MeltSeconds / MeltTime, fuel, StationSlots.Labelled(output, "×1"), side, craft: craft);
        AddChild(work);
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

    private Control Pot(int bars) {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 1);
        var level = new PotLevel { Name = "pot_level", MaxValue = Capacity, Step = 0, TooltipText = "Steel in the pot" };
        column.AddChild(level);
        var count = Style.Text("", 14, Style.Rim);
        count.Name = "pot_stock";
        count.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(count);
        live.Watch(() => Remaining(thing, bars), amount => level.Value = amount);
        live.Bind(count, text => text.Append(Mathf.CeilToInt(Remaining(thing, bars))).Append('/').Append(Capacity));
        return column;
    }

    private bool CanPour() => world.CokeFurnace.NextAction(thing) == CastingAction.Pour && world.CokeFurnace.Blocked(thing, CastingAction.Pour) == null;

    private void Pouring(Button craft) {
        var dial = new HeatDial { Level = () => thing.Heat, ShowZones = false, TooltipText = $"Steel melts at {World.Celsius(World.SteelHeat)} °C" };
        var column = dial.AddTo(Row(), live, () => World.Celsius(thing.Heat));
        column.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        column.AddChild(new PourGauge(thing));
        var hint = Style.Text("Hold the craft button or Space to cast", 14, Style.Rim);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(hint);
        var resume = kit.Button("", () => {
            var action = world.CokeFurnace.NextAction(thing);
            if (action is CastingAction.Remelt or CastingAction.Tip) panel.Player.OperateCokeFurnace(thing, action);
        });
        resume.Name = "operate_coke_furnace";
        Style.SkinPill(resume, Style.Sage);
        AddChild(resume);
        live.Watch(() => CanPour() || thing.Casting is { Phase: CastingPhase.Pouring, Worker: false, StopAt: 0 } run && run.OperatorId == world.Me.Id,
            enabled => craft.Disabled = !enabled);
        live.Watch(() => (Action: world.CokeFurnace.NextAction(thing),
            Blocked: thing.Casting?.Phase == CastingPhase.Tipping && world.CokeFurnace.Blocked(thing, CastingAction.Tip) != null),
            state => {
                resume.Visible = state.Action is CastingAction.Remelt or CastingAction.Tip;
                resume.Text = state.Action == CastingAction.Tip ? "Resume tipping" : "Remelt casting";
                resume.Disabled = state.Blocked;
            });
    }
}
