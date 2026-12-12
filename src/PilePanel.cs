using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A pile: fourteen stacks of the one resource its filter names, filled left to right and top to bottom, and a switch that turns it into compost.
/// Compost shows the same grid; under its bar is what it is composting and how long that lasts, and the fertilizer it makes.
/// </summary>
public partial class PilePanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        headingTitle.Text = thing.Compost ? "Compost" : world.PileName(thing) is string name ? $"Pile · {name}" : "Pile";
        if (thing.Compost) { headingIcon.Texture = Icons.Of("leaves"); headingIcon.Visible = true; }
        var compost = new CheckButton { ButtonPressed = thing.Compost, FocusMode = Control.FocusModeEnum.None, TooltipText = "Compost: turns leaves, grass and food into fertilizer", Name = "compost" };
        live.Tick(compost, () => thing.Compost, on => world.SetCompost(thing, on));
        panel.AddToHeader(compost);
        FilterButton();
        if (!thing.Compost) HeaderAction("stash", "Store everything this pile takes", () => moves.StoreAll(thing, moves.Materials), Style.ActionRound, "deposit");
        Well(new VBoxContainer()).AddChild(StorageGrid(7, 44));
        if (!thing.Compost) {
            Dynamic(text => text.Append(thing.Inventory.UsedSlots).Append(" of ").Append(thing.Inventory.Slots).Append(" stacks"), 14, Style.Beige);
        } else {
            var item = new ItemTooltipIcon(Icons.Of("leaves"), 40);
            var lasts = Style.Text("", 13, Style.Tan);
            var making = new ItemTooltipIcon(Icons.Of("fertilizer"), 52);
            ItemTooltip.SetPreview(making, world.Data, "fertilizer", status: "Product of composting");
            var main = new VBoxContainer(); main.AddThemeConstantOverride("separation", 10); main.AddChild(making); main.AddChild(Style.PerBatch("×1"));
            AddChild(new ProcessRow(live, Array.Empty<Control>(), "1 h", () => thing.Progress / world.Data.HourSeconds, new FuelRow("line_leaf", new Color("8fae7e"), item, lasts), main, Array.Empty<Control>()));
            live.Watch(() => {
                string? rotting = null; int units = 0;
                foreach (var pair in thing.Inventory.Items) if (world.Compostable(pair.Key, thing.Inventory.Object(pair.Key))) { rotting ??= pair.Key; units += pair.Value; }
                return (rotting, units / World.CompostBatch);
            }, now => {
                var (rotting, hours) = now;
                item.Texture = Icons.Of(rotting ?? "leaves"); item.Modulate = rotting == null ? Style.Unready : Colors.White;
                if (rotting != null) ItemTooltip.SetPreview(item, world.Data, rotting, status: "Composting");
                else { item.Popup = null; item.TooltipText = "Nothing to compost"; }
                lasts.Text = $"×{World.CompostBatch} · {hours} h";
            });
            var skip = new CheckBox { Text = "Skip food delivery", ButtonPressed = thing.SkipFood, FocusMode = Control.FocusModeEnum.None, Name = "skip_food", TooltipText = "Workers bring no food here; food you put in yourself still composts" };
            live.Tick(skip, () => thing.SkipFood, on => world.SetSkipFood(thing, on));
            AddChild(skip);
            JobButtons();
        }
        StoreBagGrid(id => world.Holds(thing, id));
    }
}
