using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>A building's item slots and its station's process row; each slot holds a single stack and shows a faint picture of what goes in it while empty.</summary>
public sealed class StationSlots(UiKit kit, ItemMoves moves, LiveUpdates live, Thing t) {
    private readonly World world = kit.World;

    /// <summary>
    /// A slot bound to one item of an inventory: a click picks it up, and <paramref name="status"/> names what its amount means here.
    /// A held stack put on it goes in when <paramref name="takes"/> allows, with <paramref name="put"/> or as storage without one; with no <paramref name="takes"/> the slot takes nothing and shakes.
    /// </summary>
    /// <param name="look">The slot's rim, for one other than a plain input's or an output's.</param>
    public ItemSlot Slot(Inventory box, string item, bool input, float size = 52, StyleBoxFlat? look = null, Func<HeldCursor, bool>? takes = null, Action<string, int>? put = null, Func<int, string>? status = null, string controls = "") {
        var (cell, count) = ItemSlot.Create($"{(input ? "input" : "output")}_{item}", size);
        cell.Icon = Icons.Of(item);
        if ((look ?? (input ? null : Style.SlotWanted)) is StyleBoxFlat rim) cell.AddThemeStyleboxOverride("normal", rim);
        moves.TakeCell(cell, box, item, t, takes, put);
        // Redrawn only when the amount held or the firebugs' count or time left changes.
        bool lantern = Lanterns.IsItem(item);
        string actions = controls.Length == 0 ? RecipeMap.AltClickHint : $"{controls} · {RecipeMap.AltClickHint}";
        live.Watch(() => {
            int held = box[item];
            int life = item == Firebugs.Item && held > 0 ? world.Firebugs.AverageMinutes(box) : -1;
            int bugs = lantern && held > 0 ? Lanterns.BugCount(box, item) : -1;
            return (Held: held, Life: life, Bugs: bugs);
        }, shown => {
            cell.AddThemeColorOverride(ItemSlot.IconNormal, shown.Held > 0 ? Colors.White : Style.Ghost);
            count.SetStack(shown.Held, shown.Bugs);
            string detail = status?.Invoke(shown.Held) ?? "";
            if (shown.Held == 0) {
                ItemTooltip.SetPreview(cell, world.Data, item, detail.Length == 0 ? "Empty" : detail, actions);
                return;
            }
            if (shown.Life >= 0) detail = detail.Length == 0 ? PageText.FirebugLife(shown.Life) : detail + PageText.FirebugLifeLine(shown.Life);
            ItemTooltip.Set(cell, world, item, status: detail, controls: actions);
        });
        return cell;
    }

    /// <summary>A slot with what one batch takes or makes under it.</summary>
    public static VBoxContainer Labelled(Control slot, string perBatch) {
        var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 10);
        column.AddChild(slot);
        if (perBatch != "") column.AddChild(Style.PerBatch(perBatch));
        return column;
    }

    /// <summary>A station's work: what one batch takes, how long it runs, what it burns and what it makes.</summary>
    public ProcessRow Machine(Action<string> walkToWork) {
        string selected = world.Selected(t);
        var recipe = world.Data.Recipes[selected];
        float seconds = recipe.Seconds / Math.Max(.01f, Rate(recipe));
        var inputs = recipe.Inputs.Select(p => (Control)StationSlot(p.Key, true, PerBatch(p.Key, p.Value)));
        // Leftovers and inputs loaded for the kept recipe stay reachable as side outputs.
        var side = t.Inventory.Items.Keys.Where(item => Leftover(recipe, item)).Select(item => (Control)StationSlot(item, false, "", 44));
        if (recipe.Byproduct is { } extra) side = side.Prepend(StationSlot(extra.Item, false, PerBatch(extra.Item, extra.Count), 44));
        var craft = CraftButton.Create(live, () => world.Waiting(t, selected));
        var work = new ProcessRow(live, inputs, LiveText.Of(text => PageText.AppendDuration(text, seconds)), () => t.Making == selected ? t.Progress / recipe.Seconds : 0,
            ShowsFuel() ? FuelSlot(recipe, seconds) : null,
            StationSlot(recipe.Output, false, PerBatch(recipe.Output, recipe.Amount), 64), side.ToArray(), CancelButton(selected), craft);
        craft.Pressed += () => {
            if (world.Selected(t) != selected) return;
            int batches = RecipeBoard.Step;
            if (world.BatchShort(t, selected) != null) work.Shake();
            kit.Run(() => world.QueueBatch(t, selected, batches, selectedOnly: true));
            if (batches == 1 && world.TooHardBlock(t, recipe) == null) walkToWork(selected);
        };
        craft.RightClicked = () => {
            if (world.Selected(t) == selected) kit.Run(() => world.Unqueue(t, selected, RecipeBoard.Step));
        };
        return work;
    }

    /// <summary>
    /// The X for the current batch while it is still being made, hidden once it is made and waits for output room.
    /// It never cancels a batch that started after the press.
    /// </summary>
    private Button CancelButton(string recipe) {
        int? shown = null, pressed = null;
        var button = kit.HeaderButton("close", "Cancel current batch\nIngredients and fuel already spent are lost.",
            () => { if (pressed is int batchNumber) world.CancelBatch(t, batchNumber); }, Style.Round(Style.Brick, 14), "cancel_batch");
        button.CustomMinimumSize = new Vector2(28, 28);
        button.AddThemeConstantOverride("icon_max_width", 14);
        button.Visible = false;
        button.ButtonDown += () => pressed = shown;
        live.Watch(() => t.Making == recipe && world.Cancellable(t) ? (int?)t.BatchNumber : null, batch => {
            shown = batch;
            button.Visible = batch.HasValue;
        });
        return button;
    }

    private string PerBatch(string item, int amount) => world.Data.VesselFor(item) != null ? $"{amount} L" : $"×{amount}";

    /// <summary>How fast the station works a recipe with the tool the acting player would work it with.</summary>
    private float Rate(RecipeDef recipe) => world.WorkRate(t.Kind, world.ToolInUse(t, recipe));

    /// <summary>The station's rate for the recipe it is on in hundredths, which changes with the tool slotted or carried.</summary>
    public int RateCode() => world.Data.Recipes.TryGetValue(world.Selected(t), out var recipe) ? (int)MathF.Round(Rate(recipe) * 100) : 0;

    /// <summary>Whether an item a station holds is neither an input nor the product of a recipe.</summary>
    private static bool Leftover(RecipeDef recipe, string item) => !recipe.Inputs.ContainsKey(item) && !recipe.Makes(item);

    /// <summary>A number that changes with which leftovers the station holds beside its recipe's inputs and product, built without allocating.</summary>
    public int SideCode() {
        if (!world.Data.Recipes.TryGetValue(world.Selected(t), out var recipe)) return 0;
        int code = 0;
        foreach (var pair in t.Inventory.Items) if (Leftover(recipe, pair.Key)) code += pair.Key.GetHashCode();
        return code;
    }

    /// <summary>Shows a fuel slot for a recipe that burns fuel, or so the player can take out fuel still in it.</summary>
    public bool ShowsFuel() => t.Burner is Inventory burner && (burner.Count > 0 || world.SelectedRecipe(t)?.Burns == true);

    /// <summary>The fuel slot and accepted fuels beside the time left on the unit already burning.</summary>
    private FuelRow FuelSlot(RecipeDef recipe, float batchSeconds) {
        var burner = t.Burner!;
        var (cell, count) = ItemSlot.Create("fuel");
        cell.AddThemeStyleboxOverride("normal", Style.SlotFuel);
        string ShownFuel() => burner.First() ?? (recipe.Burns ? recipe.Fuels[0] : World.ShownFuel(t, world.Data));
        moves.TakeCell(cell, burner, burner.First, t, held => held.Stack is { Box: 0 } stack && world.FuelFits(t, stack.Item),
            (item, units) => world.LoadFuel(t, item, units), shown: ShownFuel);
        float Remaining() {
            if (!recipe.Burns || !t.Processing || t.Progress >= recipe.Seconds) return 0;
            // Below steel heat the batch pauses, but the coal has its own clock until the next unit lights.
            if (t.Kind == ThingKind.Reinforced && !GlassBlowing.IsRecipe(t) && t.Heat < World.SteelHeat)
                return recipe.Seconds - t.Burn;
            return batchSeconds * (1 - t.Progress / recipe.Seconds);
        }
        var lasts = FuelRow.BurnTime(live, batchSeconds, Remaining);
        string burns = world.FuelWords(recipe.Fuels);
        var accepted = new HBoxContainer { Name = "burns", TooltipText = $"The {recipe.Name} recipe burns {burns}", MouseFilter = Control.MouseFilterEnum.Stop, Visible = recipe.Burns };
        accepted.AddThemeConstantOverride("separation", 2);
        foreach (string fuel in recipe.Fuels) {
            var icon = new ItemTooltipIcon(Icons.Of(fuel), 22);
            ItemTooltip.SetPreview(icon, world.Data, fuel, status: $"Fuel for {recipe.Name}");
            accepted.AddChild(icon);
        }
        live.Watch(() => { string fuel = ShownFuel(); return (fuel, burner[fuel]); }, now => {
            var (fuel, held) = now;
            bool burnable = recipe.Fuels.Contains(fuel);
            cell.Icon = Icons.Of(fuel);
            cell.AddThemeColorOverride(ItemSlot.IconNormal, held > 0 && burnable ? Colors.White : held > 0 ? Style.Brick : Style.Ghost);
            count.SetStack(held, -1);
            if (held > 0) {
                string status = burnable ? $"{held}/{burner.StackOf(fuel)} fuel capacity\nOne burns per batch" : $"The {recipe.Name} recipe cannot use it as fuel";
                string load = burnable ? $"Put {burns} here" : recipe.Burns ? $"Take it out and load {burns}" : "Take it out";
                ItemTooltip.Set(cell, world, fuel, status: status, controls: $"{SlotHint} · {load} · {RecipeMap.AltClickHint}");
            } else ItemTooltip.SetPreview(cell, world.Data, fuel, $"0/{burner.StackOf(fuel)} fuel capacity\nOne burns per batch",
                $"Put {burns} here · {RecipeMap.AltClickHint}");
        });
        return new FuelRow("line_flame", Style.Ember, cell, lasts, accepted);
    }

    /// <summary>What a click on a slot does, for its tooltip.</summary>
    public const string SlotHint = "LMB: pick up · RMB: pick up half · Shift or Ctrl: to backpack";

    /// <summary>
    /// A slot for one input or output of a station, which takes a held backpack stack as an input.
    /// Each output slot of the station’s current recipe takes back its product. Leftover slots take nothing.
    /// </summary>
    public VBoxContainer StationSlot(string item, bool input, string perBatch, float size = 52) {
        if (Array.IndexOf(Item.Keyed, item) >= 0) return ObjectSlot(item, input, perBatch, size);
        var box = t.Inventory;
        var vessel = world.Data.VesselFor(item);
        bool product = !input && world.SelectedRecipe(t)?.Makes(item) == true;
        string hint = product && vessel != null ? "Fill a backpack vessel to take this liquid"
            : product ? $"{SlotHint} · put {world.Lower(world.Data.Name(item))} from your backpack back here"
            : !input ? SlotHint : vessel != null ? $"{SlotHint} · put a filled vessel here to pour what it holds" : $"{SlotHint} · put a backpack stack here to load";
        // A liquid's input slot takes the vessels that hold some of it, at any fill.
        Func<HeldCursor, bool>? takes = input ? held => held.Stack is { Box: 0 } stack && (stack.Item == item || world.Data.VesselOf(stack.Item) != null && Vessels.LiquidIn(world.S.Backpack.Object(stack.Item)) == item)
            : product && vessel == null ? held => held.Stack is { Box: 0 } stack && stack.Item == item : null;
        // The product goes back as into storage; an input loads through the station's own rules.
        string capacity = $"/{box.StackSize}{(vessel == null ? "" : " L")}";
        var cell = Slot(box, item, input, size, takes: takes,
            put: product ? null : (held, units) => world.LoadInput(t, held, units), status: held => $"{held}{capacity}", controls: hint);
        return Labelled(cell, perBatch);
    }

    /// <summary>
    /// A slot for objects each found by its own key: it shows the lanterns or the shotguns in the box together but takes
    /// one at a time, each keeping what it holds. The tooltip describes the first object the slot gives, and a lantern slot counts its firebugs.
    /// </summary>
    private VBoxContainer ObjectSlot(string kind, bool input, string perBatch, float size) {
        var box = t.Inventory;
        bool lantern = kind == Lanterns.Item;
        var (cell, count) = ItemSlot.Create($"{(input ? "input" : "output")}_{kind}", size);
        // Only a lantern's slot counts what its first object holds.
        var firebugs = lantern ? ItemSlot.CountBadge(1, 0) : null;
        if (firebugs != null) { firebugs.Name = "firebug_count"; cell.AddChild(firebugs); }
        cell.Icon = Icons.Of(kind);
        if (!input) cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        moves.TakeCell(cell, box, () => box.FirstOfKind(kind), t,
            held => held.Stack is { Box: 0 } stack && Item.IsKind(stack.Item, kind),
            input ? (item, units) => world.LoadInput(t, item, units) : null);
        live.Watch(() => {
            string? item = box.FirstOfKind(kind);
            var unit = item == null ? null : box.Object(item);
            return (Item: item, Count: box.CountOfKind(kind), Bugs: lantern && unit != null ? Lanterns.BugCount(unit) : -1,
                Loaded: Shotguns.Loaded(unit), Damaged: Shotguns.Damaged(unit));
        }, now => {
            cell.AddThemeColorOverride(ItemSlot.IconNormal, now.Count > 0 ? Colors.White : Style.Ghost);
            count.SetStack(now.Count, -1);
            firebugs?.SetStack(0, now.Bugs);
            if (now.Item is string item) ItemTooltip.Set(cell, world, item, box.Object(item), controls: $"{SlotHint} · {RecipeMap.AltClickHint}");
            else ItemTooltip.SetPreview(cell, world.Data, kind, status: "Empty", controls: SlotHint);
        });
        return Labelled(cell, perBatch);
    }
}
