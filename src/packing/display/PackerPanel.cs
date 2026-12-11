using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>A packing station: the good it packs, its goods and empty crates, the crate being packed with how full it is, and its jobs.</summary>
public partial class PackerPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        var pick = Row(); pick.AddThemeConstantOverride("separation", 12);
        var (chosen, _) = ItemSlot.Create("pack_good", 48); chosen.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        chosen.Icon = thing.Packs == "" ? null : Icons.Of(thing.Packs);
        chosen.Text = thing.Packs == "" ? "?" : "";
        const string choose = "Choose what to pack";
        if (thing.Packs == "") chosen.TooltipText = choose;
        else {
            kit.LinkRecipeMap(chosen, () => thing.Packs);
            ItemTooltip.SetPreview(chosen, world.Data, thing.Packs, controls: $"{choose}\n{RecipeMap.AltClickHint}");
        }
        chosen.Pressed += () => { memory.PackPicking = !memory.PackPicking; Redraw(); };
        pick.AddChild(chosen);
        var packs = Style.Wrapped(thing.Packs == "" ? choose : $"Packs {world.Data.Name(thing.Packs).ToLowerInvariant()}", 16);
        packs.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; packs.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        pick.AddChild(packs);
        if (memory.PackPicking || thing.Packs == "") GoodPicker();
        if (thing.Packs != "") {
            var inputs = new Control[] { stationSlots.StationSlot(thing.Packs, true, "×1"), stationSlots.StationSlot("crate", true, "") };
            AddChild(new ProcessRow(live, inputs, LiveText.Of(text => PageText.AppendDuration(text, world.Data.PackSeconds)), () => thing.Processing ? thing.Progress / world.Data.PackSeconds : 0, null, PackedCrate(), Array.Empty<Control>()));
        }
        LoadBagGrid(id => world.Holds(thing, id));
        JobButtons();
    }

    /// <summary>Every good a crate holds as a grid of icons; the one packed now is lit.</summary>
    private void GoodPicker() {
        var picker = new GridContainer { Columns = 7 }; picker.AddThemeConstantOverride("h_separation", 6); picker.AddThemeConstantOverride("v_separation", 6);
        Well(new VBoxContainer()).AddChild(picker);
        foreach (var (id, _) in world.Data.Items.Where(p => world.Packable(p.Key)).OrderBy(p => p.Value.Name)) {
            var (cell, _) = ItemSlot.Create($"pack_{id}", 44); cell.Icon = Icons.Of(id);
            kit.LinkRecipeMap(cell, () => id);
            ItemTooltip.SetPreview(cell, world.Data, id, controls: RecipeMap.AltClickHint);
            if (id == thing.Packs) cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
            cell.Pressed += () => { world.SetPacking(thing, id); memory.PackPicking = false; Redraw(); };
            picker.AddChild(cell);
        }
    }

    /// <summary>The crate being packed, with how many of its twelve places are filled; a click picks it up.</summary>
    private VBoxContainer PackedCrate() {
        var output = thing.Output!;
        var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 10);
        var (cell, _) = ItemSlot.Create("packed_crate", 64);
        cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        cell.Icon = Icons.Of("crate");
        moves.TakeCell(cell, output, output.First, thing);
        kit.LinkRecipeMap(cell, () => "crate");
        column.AddChild(cell);
        var fill = Style.PerBatch(""); column.AddChild(fill);
        live.Watch(() => {
            string? crate = output.First();
            return (Crate: crate, Packed: crate == null ? 0 : output.Object(crate)?.Contents?.Count ?? 0);
        }, now => {
            var (crate, packed) = now;
            cell.AddThemeColorOverride(ItemSlot.IconNormal, crate != null ? Colors.White : Style.Ghost);
            if (crate != null) {
                string label = packed == 0 ? "Empty crate · take it out to keep packing" : packed == world.Data.CrateCapacity ? "Full crate" : "Crate being packed";
                ItemTooltip.Set(cell, world, crate, output.Object(crate), status: $"{label}\n{packed}/{world.Data.CrateCapacity} spaces",
                    controls: $"{StationSlots.SlotHint} · {RecipeMap.AltClickHint}");
            } else ItemTooltip.SetPreview(cell, world.Data, "crate", status: "The crate being packed shows here", controls: RecipeMap.AltClickHint);
            fill.Text = $"{packed} / {world.Data.CrateCapacity}";
        });
        return column;
    }
}
