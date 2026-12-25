using Godot;

namespace ChopChopMeow;

/// <summary>Offers a downed player without a cabin to wake in the skip to morning, or to wait for the respawn.</summary>
public partial class RecoveryPrompt : PanelContainer {
    private readonly World world;
    private readonly Label reason;
    private readonly Button skip;
    private bool? shownAllowed;
    private bool dismissed;

    public RecoveryPrompt(UiKit kit) {
        world = kit.World;
        Name = "recovery_prompt"; Visible = false;
        Style.Centered(this, 490, 210);
        var body = new VBoxContainer(); body.AddThemeConstantOverride("separation", 14); AddChild(body);
        body.AddChild(Style.Heading("Skip to morning?", 24));
        reason = Style.Text("", 15, Style.Rim, wrap: true); body.AddChild(reason);
        var actions = new HBoxContainer(); actions.AddThemeConstantOverride("separation", 10); body.AddChild(actions);
        skip = kit.Button("Skip to morning", () => world.Deaths.SkipMorning()); skip.Name = "skip_morning";
        actions.AddChild(skip);
        actions.AddChild(kit.Button("Wait for respawn", () => { dismissed = true; Visible = false; }));
        world.Replaced += Refresh;
    }

    /// <summary>Shows or hides the prompt to match the player's state, unless the player chose to wait.</summary>
    public void Refresh() {
        bool eligible = world.Me.RespawnIn > 0 && !world.Deaths.HasCabin();
        if (!eligible) dismissed = false;
        bool show = eligible && !dismissed && !world.Deaths.ShowingImpale;
        Visible = show;
        if (!show) { shownAllowed = null; return; }
        bool allowed = world.Deaths.CanSkipMorning;
        if (shownAllowed == allowed) return;
        shownAllowed = allowed;
        skip.Disabled = !allowed;
        reason.Text = allowed
            ? "With no cabin to respawn in, you'll be left alone in the dark."
            : "Unable to skip while the other player is awake.";
    }
}
