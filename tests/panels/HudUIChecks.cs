using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunHudUIChecks() {
        await TestClean(CheckTheCornerShowsTheDayAndTime);
        await TestClean(CheckTheMoonButNotTheSunHasATideTooltip);
    }

    /// <summary>The right corner shows the clock, leaving the needs, bank and pack elsewhere.</summary>
    private async Task CheckTheCornerShowsTheDayAndTime() {
        await Until(() => corner.Clock.IsVisibleInTree() && HasLabel(corner.Clock, $"Day {world.Day} · {(int)world.Hour}:"),
            "the corner clock showing the current day and time", 2);
        foreach (string label in new[] { "Health", "Food", "Water", "coins", "Pack" })
            Require(!HasLabel(corner, label), $"The right corner should leave {label} off the clock display.");
        await KeyStroke(Key.B);
        await Until(() => panel.Visible, "the building panel opening", 2);
        Require(!corner.Clock.GetGlobalRect().Intersects(panel.GetGlobalRect()), "the open panel should leave the whole clock and season visible.");
        await CloseWithEsc();
    }

    private async Task CheckTheMoonButNotTheSunHasATideTooltip() {
        var dial = (DayDial)corner.Clock.FindChild("sky_dial", true, false);
        RunUntilMorning(Hosted);
        await Until(() => !world.MoonUp, "the window showing daytime", 2);
        Require(dial.GetTooltip(dial.Marker) == "", "Hovering the sun should not show a tide forecast.");
        RunUntilNight(Hosted);
        await Until(() => world.MoonUp, "the window showing nighttime", 2);
        var at = WindowPoint(dial, dial.Marker);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Until(() => GetViewport().GuiGetHoveredControl() == dial, "the moon receiving the pointer", 2);
        string tip = dial.GetTooltip(dial.Marker);
        // The days and which tide comes next are the simulation's, checked in SandChecks; this checks the wording.
        Require(System.Text.RegularExpressions.Regex.IsMatch(tip, @"^\d+(\.\d)? days? till (high|low) tide$"),
            $"Hovering the moon should say how many days till the next high or low tide, got '{tip}'.");
        Require(dial.GetTooltip(Vector2.One) == "", "The forecast should only be on the moon, not the rest of the clock.");
        at = GetViewport().GetVisibleRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        RunUntilMorning(Hosted);
        await Until(() => !world.MoonUp && GetViewport().GuiGetHoveredControl() != dial, "returning to daytime with the pointer off the dial", 2);
    }

    /// <summary>Food under 15% keeps the screen edges glowing.</summary>
    private async Task CheckLowFoodGlowsScreenEdges() {
        float fed = world.Hunger; SetNeeds(Hosted, hunger: 10);
        await Until(() => damageEdges.Strength >= .15f, "the screen edges glowing with food under 15%", 3);
        SetNeeds(Hosted, hunger: fed);
    }
}
