using System.Collections.Generic;
using System.Linq;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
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
            var detail = card.FindChild("inputs", true, false) is Control { Visible: true } inputs
                ? inputs : card.FindChild("lacks", true, false) as Control;
            Require(name is { Visible: true } && detail is { Visible: true }, $"The card for {id} must show its name and ingredients or tool message.");
            var textBounds = name.GetGlobalRect().Merge(detail.GetGlobalRect());
            Require(Mathf.Abs(textBounds.GetCenter().Y - bounds.GetCenter().Y) <= 1,
                $"The card for {id} must center its name and ingredients or tool message vertically.");
        }
    }
}
