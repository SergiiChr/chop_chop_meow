using Godot;

namespace ChopChopMeow;

/// <summary>Reads the trading post's page for its UI checks.</summary>
public partial class Game {
    /// <summary>What the bank shows under its wages: today's sale coins and their colour.</summary>
    /// <summary>Runs the server's world until every trade cart is home from Town, by the ferry.</summary>
    private void CartsReturn() {
        for (int i = 0; i < 1600 && Hosted.Orders.Count > 0; i++) Hosted.Tick(.25f);
        Checks.Require(Hosted.Orders.Count == 0, "every cart should be home from Town within 400 seconds");
    }

    private (string Text, Color Color) BankRevenue() => GetTree().Root.FindChild("bank_revenue", true, false) is Label line ? (line.Text, line.GetThemeColor("font_color")) : ("", default);
}
