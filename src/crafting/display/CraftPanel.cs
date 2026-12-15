using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The personal crafting menu: the recipe board, then what is being made by hand and what waits after it.</summary>
public partial class CraftPanel(PageTools tools) : PagePanel(tools) {
    private string? picked, defaultRecipe;
    private bool opened;

    private string Selected => picked ?? (world.Making != "" ? world.Making : world.Crafting.Count > 0 ? world.Crafting[0].Recipe : defaultRecipe ??= world.HandRecipes.First());

    protected override void Build() {
        headingIcon.Texture = Icons.Of("menu_crafting"); headingIcon.Visible = true;
        headingIcon.TooltipText = "Crafting by hand. A crafting bench works twice as fast.";
        string selected = Selected;
        AddChild(new RecipeBoard(kit, live, memory, panel, Redraw, null, opened ? null : selected, () => Selected, SelectRecipe));
        opened = true;
        CraftQueue(selected);
        BagGrid(null, wanted: id => world.HandRecipes.Any(r => world.Data.Recipes[r].Inputs.ContainsKey(id)));
    }

    private void SelectRecipe(string recipe) {
        if (recipe == picked) return;
        picked = recipe;
        RedrawLater();
    }

    /// <summary>The selected recipe's inputs and product, its Craft button and any progress while it is being made.</summary>
    private void CraftQueue(string selected) {
        RedrawOnChange(() => (Selected, World.QueueCode(world.Crafting)));
        var recipe = world.Data.Recipes[selected];
        var inputs = recipe.Inputs.Select(p => (Control)RecipeSlot($"queue_input_{p.Key}", p.Key, $"×{p.Value}", 52));
        var product = RecipeSlot("making", recipe.Output, $"×{recipe.Amount}", 64);
        var craft = CraftButton.Create(live, () => world.Waiting(null, selected));
        craft.Pressed += () => { if (Selected == selected) kit.Run(() => world.Craft(selected, RecipeBoard.Step)); };
        craft.RightClicked = () => { if (Selected == selected) kit.Run(() => world.CancelCraft(selected, RecipeBoard.Step)); };
        float Rate() => world.WorkRate(null, world.ToolInUse(null, recipe));
        RedrawOnChange(Rate);
        var work = new ProcessRow(live, inputs, LiveText.Of(text => PageText.AppendDuration(text, recipe.Seconds / Rate())),
            () => world.Making == selected ? world.CraftTime / recipe.Seconds : 0, null, product, [], craft: craft);
        AddChild(work);
        AddChild(new QueueStrip(kit, live));
        var status = Style.Text("", 14, Style.Warn); AddChild(status);
        bool Working() => world.Making != "" ? world.Making == selected : world.Crafting.Count > 0 && world.Crafting[0].Recipe == selected;
        live.Watch(() => (Active: Working(), Stalled: world.CraftRate <= 0), state => {
            bool noTool = state.Stalled && recipe.Tool != "";
            status.Visible = state.Active;
            status.Text = noTool ? $"Waiting for a {recipe.Tool} in your backpack" : "Crafting goes on while you stand still.";
            status.AddThemeColorOverride("font_color", noTool ? Style.Warn : Style.Beige);
        });
    }

    /// <summary>A slot in the craft row with what one batch takes or makes under it.</summary>
    private VBoxContainer RecipeSlot(string name, string item, string perBatch, float size) {
        var (cell, _) = ItemSlot.Create(name, size); cell.Icon = Icons.Of(item);
        kit.LinkRecipeMap(cell, () => item);
        ItemTooltip.SetPreview(cell, world.Data, item, controls: RecipeMap.AltClickHint);
        return StationSlots.Labelled(cell, perBatch);
    }
}
