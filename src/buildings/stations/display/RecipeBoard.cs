using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A list of recipe cards under a heading for each group of what they make, which closes and opens on a click.
/// Each card shows the product and its name, the picture faded while the backpack or the tool falls short; what it takes is in its popup.
/// By hand a click queues a batch. At a station a click shows the recipe's details bigger, and a double-click queues a batch and loads it from the backpack.
/// Shift queues 5 and Ctrl 10, at a station loading them too; a right-click takes as many waiting batches off.
/// At a station the card of the recipe it is on has a thin outline, and the one workers keep producing a thick one with their hard hat on top.
/// </summary>
/// <param name="station">Null when crafting by hand.</param>
/// <param name="openOn">A recipe whose group the board opens, for a page opening rather than drawing again.</param>
/// <param name="occupied">Shows that a station's slots are taken, when it cannot turn to the recipe queued; null by hand.</param>
/// <param name="service">The Weapon station’s service selection, read and changed by its card and the recipe cards.</param>
public partial class RecipeBoard(UiKit kit, LiveUpdates live, PageMemory memory, SidePanel panel, Action redraw, Thing? station, string? openOn, Action? occupied = null, (Func<bool> Selected, Action<bool> Select)? service = null) : VBoxContainer {
    private readonly World world = kit.World;

    /// <summary>How far the hard hat on the recipe workers keep producing stands out over the top of a card.</summary>
    private const int HatRise = 18;

    /// <summary>How many batches a click queues or takes off: 10 with Ctrl, 5 with Shift, else 1.</summary>
    public static int Step => Input.IsKeyPressed(Key.Ctrl) ? 10 : Input.IsKeyPressed(Key.Shift) ? 5 : 1;

    private string Hint => station != null
        ? $"LMB: Show details.\nDouble click: Make 1.\nShift/Ctrl-click: Make 5/10.\nRight-click: undo 1/5/10 respectively.\n{RecipeMap.AltClickHint}"
        : $"Click: queue 1.\nShift/Ctrl-click: queue 5/10.\nRight-click: undo 1/5/10 respectively.\n{RecipeMap.AltClickHint}";

    /// <summary>What a recipe is called on its card: its product's name, or the recipe's own with a byproduct.</summary>
    public static string Title(World world, RecipeDef r) => r.Byproduct == null ? world.Data.Name(r.Output) : r.Name;

    /// <summary>Seconds a batch takes here with the tool at hand.</summary>
    private float Seconds(RecipeDef r) => r.Seconds / world.WorkRate(station?.Kind, world.ToolInUse(station, r));

    /// <summary>The groups' headings and cards in a list that scrolls once it outgrows the room the page leaves it.</summary>
    public override void _Ready() {
        var recipes = world.RecipesAt(station).ToList();
        if (openOn != null) memory.ClosedGroups.Remove(world.Data.Recipes[openOn].Group);
        var list = new ScrollContainer { Name = "recipe_list", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        // Room at the right for the scroll bar and the pills on the cards' corners.
        var room = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; room.AddThemeConstantOverride("margin_right", 12);
        var groups = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; groups.AddThemeConstantOverride("separation", 6);
        AddChild(list); list.AddChild(room); room.AddChild(groups);
        panel.ShowPageRows(list, room);
        if (service is { } choice) groups.AddChild(CardRow(ServiceCard(choice.Selected, choice.Select)));
        foreach (var group in Enum.GetValues<RecipeGroup>()) {
            var ids = recipes.Where(id => world.Data.Recipes[id].Group == group).ToList();
            if (ids.Count == 0) continue;
            bool open = !memory.ClosedGroups.Contains(group);
            groups.AddChild(Heading(group, ids, open));
            if (!open) continue;
            // Two cards a row; an odd last card keeps its half beside an empty one.
            var cards = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; cards.AddThemeConstantOverride("separation", station != null ? 12 : 8);
            groups.AddChild(cards);
            for (int i = 0; i < ids.Count; i += 2) cards.AddChild(CardRow(Card(ids[i]), i + 1 < ids.Count ? Card(ids[i + 1]) : null));
        }
    }

    /// <summary>A group's heading: an arrow, its name and how many recipes it holds; a closed one that hides the recipe workers keep making wears their hard hat.</summary>
    private Button Heading(RecipeGroup group, List<string> ids, bool open) {
        var heading = kit.Button("", () => { if (!memory.ClosedGroups.Remove(group)) memory.ClosedGroups.Add(group); redraw(); });
        heading.Name = $"group_{group}"; heading.TooltipText = open ? "Click to close this group" : "Click to open this group";
        Style.Skin(heading, Style.None, Style.None);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); row.AddThemeConstantOverride("separation", 8);
        heading.AddChild(row);
        var chevron = Style.Glyph(Style.DisclosureGlyph(open), 14, Style.Beige);
        chevron.SizeFlagsVertical = SizeFlags.ShrinkCenter; chevron.MouseFilter = MouseFilterEnum.Ignore; row.AddChild(chevron);
        row.AddChild(Style.Text(group.ToString(), 15, Style.Beige, Style.Head));
        var count = Style.Pill(ids.Count.ToString(), Style.CountPill, Style.Beige, 11); count.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(count);
        if (!open && station != null && ids.Contains(station.Keep)) {
            var hat = Style.Icon(Icons.Of("hardhat"), 22); hat.Name = "kept"; hat.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(hat);
        }
        row.AddChild(new ColorRect { Color = new Color(Style.Beige, .3f), CustomMinimumSize = new Vector2(0, 2), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        return heading;
    }

    /// <summary>Lines up one or two cards, keeping an unpaired card the same width.</summary>
    private static HBoxContainer CardRow(ItemSlot left, ItemSlot? right = null) {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(left);
        row.AddChild((Control?)right ?? new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        return row;
    }

    /// <summary>The station's service card uses the same face and selection rim as a recipe card.</summary>
    private ItemSlot ServiceCard(Func<bool> selected, Action<bool> select) {
        var (cell, _, _) = CardFace("service_weapon", "Service a weapon", Icons.Of(Shotguns.Item), 1);
        cell.TooltipText = "Show the Service input and output.";
        live.Watch(selected, on => Style.Skin(cell, on ? Style.PlateSelected : Style.PlateNormal, on ? Style.PlateSelected : Style.PlateHover));
        cell.Pressed += () => select(true);
        return cell;
    }

    /// <summary>The face shared by recipe and service cards, with an icon, an optional count and the name.</summary>
    private static (ItemSlot Cell, TextureRect Icon, HBoxContainer Face) CardFace(string id, string title, Texture2D? icon, int amount) {
        const int MinHeight = 64, Inset = 8;
        var (cell, _) = ItemSlot.Create(id);
        cell.CustomMinimumSize = new Vector2(0, MinHeight); cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var padding = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        padding.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        padding.AddThemeConstantOverride("margin_left", Inset); padding.AddThemeConstantOverride("margin_right", Inset);
        padding.AddThemeConstantOverride("margin_top", Inset); padding.AddThemeConstantOverride("margin_bottom", Inset);
        cell.AddChild(padding);
        // The button does not take its children's size on its own, so leave room for every line they wrap onto.
        padding.MinimumSizeChanged += () => cell.CustomMinimumSize = new Vector2(0, Math.Max(MinHeight, padding.GetCombinedMinimumSize().Y));
        var face = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        face.AddThemeConstantOverride("separation", 8); padding.AddChild(face);
        var product = Style.Icon(icon, 42); product.Name = "product"; product.SizeFlagsVertical = SizeFlags.ShrinkCenter; face.AddChild(product);
        if (amount > 1) product.AddChild(Style.Corner(Style.Pill($"×{amount}", Style.BeigePill, Style.Ink, 11), 1, 1, 5));
        var name = Style.Text(title, 13, Style.Ink, wrap: true);
        name.Name = "recipe_name"; name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.SizeFlagsVertical = SizeFlags.ShrinkCenter; face.AddChild(name);
        return (cell, product, face);
    }

    /// <summary>A recipe card with what it makes and the queued count in the upper corner.</summary>
    private ItemSlot Card(string id) {
        var r = world.Data.Recipes[id];
        var (cell, product, face) = CardFace($"craft_{id}", Title(world, r), Icons.Of(r.Output), r.Amount);
        kit.LinkRecipeMap(cell, () => r.Output);
        if (r.Byproduct is { } extra) {
            var byproduct = Style.Icon(Icons.Of(extra.Item), 28);
            byproduct.Name = "byproduct";
            byproduct.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            byproduct.AddChild(Style.Corner(Style.Pill($"×{extra.Count}", Style.BeigePill, Style.Ink, 10), 1, 1, 2));
            face.AddChild(byproduct);
        }
        // What a batch takes and the tool it lacks are in the popup; the picture fades while the recipe cannot be made from the backpack now.
        live.Watch(() => world.HasToolFor(station, r) && (station != null ? world.CarriesBatch(r.Inputs) : world.CanCraft(id)),
            ready => product.Modulate = ready ? Colors.White : Style.Faded);
        var queued = ItemSlot.CountBadge(1, 0); queued.Name = "queued"; cell.AddChild(queued);
        live.Watch(() => world.Waiting(station, id), waiting => queued.Text = waiting > 0 ? waiting.ToString() : "");
        if (station != null) {
            // The recipe workers keep producing has a thick outline with a hard hat on top; the recipe the station is on has a thinner outline of its own.
            var hat = Style.Corner(Style.Icon(Icons.Of("hardhat"), 34), .5f, 0, HatRise); hat.Name = "kept"; cell.AddChild(hat);
            live.Watch(() => (Kept: station.Keep == id, On: service?.Selected() != true && world.Selected(station) == id), state => {
                var plate = state.Kept ? Style.PlateKept : state.On ? Style.PlateSelected : Style.PlateNormal;
                Style.Skin(cell, plate, state.Kept || state.On ? plate : Style.PlateHover);
                hat.Visible = state.Kept;
            });
        } else Style.Skin(cell, Style.PlateNormal, Style.PlateHover);
        // A double-click is a press, a release and a second press: its second release presses the card again, which does nothing more.
        // At a station its first press opens its details like any click.
        bool doubled = false;
        cell.Pressed += () => {
            if (doubled) { doubled = false; return; }
            service?.Select(false);
            int step = Step;
            if (station == null) kit.Run(() => world.Craft(id, step));
            else if (step > 1) Queue(step);
            else panel.Details.Open(new RecipePopup(world, station, r, Seconds(r), Hint, RecipeDetails.Zoom));
        };
        cell.DoubleClicked = () => {
            doubled = true;
            if (station == null) return;
            Queue(1);
            panel.Player.WalkToWork(station, id);
        };
        // The server answers a refusal, or a batch short of items or fuel, with its reason; the slots shake at once.
        void Queue(int batches) {
            service?.Select(false);
            bool refused = world.SwitchBlock(station!, id) != null || world.BatchShort(station!, id) != null;
            kit.Run(() => world.QueueBatch(station!, id, batches));
            if (refused) occupied?.Invoke();
        }
        cell.RightClicked = () => kit.Run(() => { if (station != null) world.Unqueue(station, id, Step); else world.CancelCraft(id, Step); });
        void Describe(StringBuilder text) {
            text.Append(r.Name);
            if (r.Amount > 1) text.Append($" ×{r.Amount}");
            if (r.Byproduct is { } extra) text.Append($" + {extra.Count} {world.Data.Name(extra.Item)}");
            text.Append("\nRequires: "); PageText.AppendNeeds(world, text, r.Inputs);
            text.Append($"\n{Seconds(r):0.#} s\n").Append(Hint);
        }
        cell.Popup = () => new RecipePopup(world, station, r, Seconds(r), Hint);
        live.Bind(shown => cell.TooltipText = shown, Describe);
        return cell;
    }
}

/// <summary>
/// A recipe's hover popup: its name, its product's description, what it requires with the amount the backpack is short of, where its tool is, how long it takes,
/// what its product is used for and what clicks do.
/// A click on a station's card shows the same popup bigger, by <paramref name="zoom"/>.
/// </summary>
public partial class RecipePopup(World world, Thing? station, RecipeDef r, float seconds, string hint, float zoom = 1) : VBoxContainer {
    /// <summary>Most uses the popup pictures before it counts the rest.</summary>
    private const int MaxUses = 5;

    /// <summary>A size in pixels at the popup's zoom.</summary>
    private int Px(float size) => (int)Math.Round(size * zoom);

    public override void _Ready() {
        AddThemeConstantOverride("separation", Px(6));
        AddChild(Style.Text($"{r.Name}{(r.Amount > 1 ? $" ×{r.Amount}" : "")}", Px(17), Style.Rim, Style.Head));
        if (world.Data.DescriptionOf(r.Output) is { Length: > 0 } description) {
            // As wide as a row, its name and what it holds, so a long one wraps rather than widening the popup.
            var about = Style.Text(description, Px(13), Style.Beige, wrap: true); about.Name = "description"; about.CustomMinimumSize = new Vector2(Px(62 + 8 + 250), 0);
            AddChild(about);
        }
        // Each requirement takes a line of its own, so the pictures stand in a column.
        var requires = new VBoxContainer { Name = "requires", SizeFlagsVertical = SizeFlags.ShrinkCenter }; requires.AddThemeConstantOverride("separation", Px(2));
        Row("Requires", requires);
        foreach (var (item, amount) in r.Inputs) {
            var need = new HBoxContainer(); need.AddThemeConstantOverride("separation", Px(6)); requires.AddChild(need);
            need.AddChild(Style.Icon(Icons.Of(item), Px(26)));
            need.AddChild(Style.Text($"{amount} {world.Data.Name(item)}", Px(14), Style.Rim));
            if (world.Carried(item) < amount) need.AddChild(Style.Text($"you have {world.Carried(item)}", Px(14), Style.Warn));
        }
        if (r.Byproduct is { } extra) {
            var makes = Line("Makes");
            makes.AddChild(Style.Icon(Icons.Of(r.Output), Px(26)));
            makes.AddChild(Style.Text($"{r.Amount} {world.Data.Name(r.Output)}", Px(14), Style.Rim));
            makes.AddChild(Style.Icon(Icons.Of(extra.Item), Px(26)));
            makes.AddChild(Style.Text($"{extra.Count} {world.Data.Name(extra.Item)}", Px(14), Style.Rim));
        }
        if (r.Tool != "") ToolLine();
        Line("Time").AddChild(Style.Text($"{seconds:0.#} s", Px(14), Style.Rim));
        var uses = world.Data.UsedFor(r.Output).ToList();
        if (uses.Count > 0) {
            var used = Line("Used for"); used.Name = "used_for";
            foreach (string use in uses.Take(MaxUses)) { var icon = Style.Icon(Icons.Of(use), Px(26)); icon.Name = $"use_{use}"; used.AddChild(icon); }
            used.AddChild(Style.Text(uses.Count == 1 ? world.Data.Name(uses[0]) : uses.Count > MaxUses ? $"and {uses.Count - MaxUses} more" : "", Px(14), Style.Rim));
        }
        AddChild(new HSeparator());
        AddChild(Style.Text(hint, Px(12), Style.Beige));
    }

    /// <summary>A row with its name on the left and what it holds flowing beside it.</summary>
    private HFlowContainer Line(string name) {
        var value = new HFlowContainer { CustomMinimumSize = new Vector2(Px(250), 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        value.AddThemeConstantOverride("h_separation", Px(6)); value.AddThemeConstantOverride("v_separation", Px(2));
        Row(name, value);
        return value;
    }

    /// <summary>A row with its name on the left, level with the top of what it holds beside it.</summary>
    private void Row(string name, Control value) {
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", Px(8)); AddChild(row);
        var key = Style.Text(name, Px(12), Style.Beige); key.CustomMinimumSize = new Vector2(Px(62), Px(30)); key.SizeFlagsVertical = SizeFlags.ShrinkBegin; row.AddChild(key);
        value.SizeFlagsHorizontal = SizeFlags.ExpandFill; row.AddChild(value);
    }

    /// <summary>
    /// Where the recipe's tool is: green when it is ready to work with, slotted at a station or carried by hand;
    /// yellow when a station's slot is empty and the player carries it, which works for them but not for a worker; red when there is none.
    /// </summary>
    private void ToolLine() {
        string? fixedTool = station == null ? null : world.Data.FixedTool(station.Kind, r.Tool);
        string? slotted = station != null ? world.BenchTool(station, r) : null;
        string? carried = fixedTool == null ? world.BestTool(r) : world.Carried(fixedTool) > 0 ? fixedTool : null;
        string? ready = station != null ? slotted : carried;
        string shown = ready ?? carried ?? world.Data.PlainestTool(r.Tool, r.Tier, station?.Kind);
        var line = Line("Tool"); line.Name = "tool_line";
        line.AddChild(Style.Icon(Icons.Of(shown), Px(26)));
        line.AddChild(Style.Text(world.Data.Name(shown), Px(14), Style.Rim));
        var state = ready != null ? Style.Text("available", Px(14), Style.Ready) : carried != null ? Style.Text("in your backpack", Px(14), Style.Held) : Style.Text("not available", Px(14), Style.Warn);
        state.Name = "tool_state"; line.AddChild(state);
        // A note under the line takes its whole width: who cannot use a carried tool, or how to come by a missing one that needs no tool itself.
        string hint = ready != null ? "" : fixedTool != null ? $"Fit one {world.Lower(world.Data.Name(fixedTool))} in the {r.Tool} slot."
            : carried != null ? "Workers can't use it until it is slotted."
            : world.TooHardBlock(station, r) is string tooHard ? tooHard
            : world.Data.RecipeOf(shown) is { Hand: true, Tool: "" } making ? $"Make one by hand: {PageText.Cost(world, making.Inputs)}" : "";
        if (hint != "") { var note = Style.Text(hint, Px(12), Style.Beige); note.Name = "tool_hint"; note.CustomMinimumSize = new Vector2(Px(250), 0); line.AddChild(note); }
    }
}

/// <summary>
/// What waits in the hand's queue, one slot per recipe in the order first queued; a right-click takes 1, 5 or 10 batches off.
/// The page draws it again when the queue's recipes change.
/// </summary>
public partial class QueueStrip(UiKit kit, LiveUpdates live) : HBoxContainer {
    public override void _Ready() {
        var world = kit.World;
        var queue = world.Crafting;
        Name = "queue";
        AddThemeConstantOverride("separation", 10);
        if (queue.Count == 0) return;
        AddChild(Style.Text("Next", 14, Style.Beige));
        foreach (var q in queue) {
            var r = kit.World.Data.Recipes[q.Recipe];
            var (cell, count) = ItemSlot.Create($"queued_{q.Recipe}", 44); cell.Icon = Icons.Of(r.Output);
            kit.LinkRecipeMap(cell, () => r.Output);
            cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
            string id = q.Recipe;
            // The server's answer brings a new list, so the count is read from the world each time.
            live.Watch(() => world.Waiting(null, id), n => { count.Text = n.ToString(); cell.TooltipText = $"{r.Name} · {n} waiting\nRight-click: take 1, 5 or 10 off\n{RecipeMap.AltClickHint}"; });
            cell.RightClicked = () => kit.Run(() => world.CancelCraft(id, RecipeBoard.Step));
            AddChild(cell);
        }
    }
}
