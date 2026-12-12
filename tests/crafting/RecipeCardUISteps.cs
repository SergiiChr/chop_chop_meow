using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Waits for Godot to size the names within the cards it has added to the recipe board.</summary>
    private async Task WaitForRecipeCardLayout(IEnumerable<string> recipes) =>
        await Until(() => recipes.All(id => Named($"craft_{id}") is { } card
            && card.FindChild("recipe_name", true, false) is Label name
            && name.GetGlobalRect().HasArea()
            && Mathf.Abs(name.GetGlobalRect().GetCenter().Y - card.GetGlobalRect().GetCenter().Y) <= 1),
            "the recipe cards laying out their names", 2);

    /// <summary>Reads the drawn controls of each recipe card, including cards further down the scroll area.</summary>
    private void RequireRecipeCardsFit(IEnumerable<string> recipes) {
        foreach (string id in recipes) {
            var card = Named($"craft_{id}");
            Require(card != null, $"The card for {id} must show on its recipe board.");
            var bounds = card.GetGlobalRect();
            var product = card.FindChild("product", true, false) as TextureRect;
            Require(product is { Visible: true, Texture: not null }, $"The card for {id} must show its product icon.");
            var content = card.FindChildren("*", "Label", true, false).Concat(card.FindChildren("*", "TextureRect", true, false))
                .OfType<Control>().Where(c => c.IsVisibleInTree() && c.Name != "queued" && c.Name != "kept");
            foreach (var part in content) {
                Require(bounds.Grow(-4).Encloses(part.GetGlobalRect()),
                    $"The card for {id} must keep {part.Name} inside its rim. Card {bounds}, content {part.GetGlobalRect()}.");
                if (part is Label label)
                    Require(label.GetVisibleLineCount() == label.GetLineCount(), $"The card for {id} must show all of '{label.Text}'.");
            }
            Require(Mathf.Abs(product.GetGlobalRect().GetCenter().Y - bounds.GetCenter().Y) <= 1,
                $"The card for {id} must center its product icon vertically.");
            var name = card.FindChild("recipe_name", true, false) as Label;
            Require(name is { Visible: true }, $"The card for {id} must show its name.");
            Require(Mathf.Abs(name.GetGlobalRect().GetCenter().Y - bounds.GetCenter().Y) <= 1, $"The card for {id} must center its name vertically.");
            Require(card.FindChild("inputs", true, false) == null && card.FindChild("lacks", true, false) == null, $"The card for {id} must leave what it takes and the tool it lacks to its popup.");
        }
    }
}
