using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The settlement's full-screen Land ownership map and details for the claim under the pointer.</summary>
public partial class LandOwnershipMap : Control {
    public const string Title = "Land ownership";
    private static readonly StyleBoxFlat MapFrame = Style.Flat(Style.Line, 12, 4, new Color(Style.Rim, .55f), 2);
    private static readonly StyleBoxFlat KeyCard = Style.Flat(Style.Line, 12, 15, new Color(Style.Rim, .42f), 1);
    private readonly LandOwnershipChart chart;
    private readonly Label claimName, owner, price, hint, funds;
    private readonly Button centerOnPlayer, buy, surveyMode;
    private readonly VBoxContainer claimDetails;
    private readonly GeologicalSurveyPanel survey;
    private readonly Control surveyKey;
    private readonly World world;
    private (LandClaim? Claim, bool Owned, bool Selected, long Bank, int Coins)? shown;

    public LandOwnershipMap(UiKit kit) {
        world = kit.World;
        Name = "land_ownership_map";
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var backdrop = new ColorRect { Color = Style.Line };
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);
        var board = new PanelContainer();
        board.AddThemeStyleboxOverride("panel", Style.Board);
        board.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 20);
        AddChild(board);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        board.AddChild(column);

        var header = new HBoxContainer();
        column.AddChild(header);
        var icon = Style.Icon(Icons.Of("menu_land_ownership"), 42);
        header.AddChild(icon);
        var title = Style.Heading(Title, 34);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        if (GeologicalSurveyReview.Active)
            header.AddChild(Style.Text($"Survey fixture · {GeologicalSurveyReview.SamplePrice}-coin sample quote", 17, Style.Rim));
        surveyMode = MapButton(kit, GeologicalSurveyPanel.Title, "geological_survey", ToggleSurvey);
        header.AddChild(surveyMode);
        header.AddChild(kit.HeaderButton("close", "Close · Esc", Close, Style.CloseRound, "land_ownership_close"));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 18);
        column.AddChild(body);
        chart = new LandOwnershipChart(world, RefreshDetails);
        var mapColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        mapColumn.AddThemeConstantOverride("separation", 10);
        body.AddChild(mapColumn);

        var tools = new HBoxContainer();
        tools.AddThemeConstantOverride("separation", 8);
        tools.AddChild(MapButton(kit, "Whole map", "land_ownership_whole", chart.ShowWholeMap));
        centerOnPlayer = MapButton(kit, "Center on me", "land_ownership_center", chart.CenterOnPlayer);
        tools.AddChild(centerOnPlayer);
        tools.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        tools.AddChild(MapButton(kit, "−", "land_ownership_zoom_out", () => chart.ZoomBy(.8f), "Zoom out"));
        tools.AddChild(MapButton(kit, "+", "land_ownership_zoom_in", () => chart.ZoomBy(1.25f), "Zoom in"));
        mapColumn.AddChild(tools);

        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride("panel", MapFrame);
        var clip = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(clip);
        chart.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        clip.AddChild(chart);
        mapColumn.AddChild(frame);

        var shortcuts = new HBoxContainer();
        shortcuts.AddThemeConstantOverride("separation", 8);
        var mouse = Style.Glyph("line_mouse", 22, Style.Rim);
        mouse.FlipH = true;
        shortcuts.AddChild(mouse);
        shortcuts.AddChild(Style.Text("Drag to pan · Scroll to zoom", 16, Style.Rim));
        mapColumn.AddChild(shortcuts);

        var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2(308, 0) };
        sidebar.AddThemeConstantOverride("separation", 12);
        body.AddChild(sidebar);
        var card = Card(sidebar, Style.Well);
        claimDetails = new VBoxContainer();
        claimDetails.AddThemeConstantOverride("separation", 9);
        card.AddChild(claimDetails);
        survey = new GeologicalSurveyPanel(kit, chart);
        card.AddChild(survey);
        var details = claimDetails;
        details.AddChild(Style.WellLabel("Claim details"));
        claimName = Style.Text("", 26, Style.Ink, Style.Head, wrap: true);
        owner = Style.Text("", 17, Style.Ink);
        price = Style.Text("", 19, Style.Ink, Style.Bold);
        hint = Style.Text("Point to explored land to see the claim. Select it to keep its details open.", 17, Style.Tan, wrap: true);
        funds = Style.Text("", 17, Style.Ink, wrap: true);
        foreach (var row in new[] { claimName, owner, price, hint, funds }) details.AddChild(row);
        owner.Name = "land_claim_owner";
        price.Name = "land_claim_price";
        buy = MapButton(kit, "Buy claim", "buy_land_claim", BuyClaim);
        details.AddChild(buy);
        RefreshDetails();

        var key = Card(sidebar, KeyCard);
        key.AddChild(Style.Text("Map key", 20, Style.Rim, Style.Head));
        KeyRow(key, Style.Rim, "You", circle: true);
        KeyRow(key, LandOwnershipChart.Owned, "Your land");
        KeyRow(key, LandOwnershipChart.StateProperty, "State property");
        KeyRow(key, LandOwnershipChart.Fog, "Unexplored", filled: true);
        surveyKey = KeyRow(key, LandOwnershipChart.SurveyLine, "Survey zone");
        surveyKey.Hide();

        kit.HoldWhile(() => Visible);
        kit.World.Replaced += Close;
    }

    public void Open() {
        Show();
        chart.CenterOnPlayer();
        Refresh();
    }

    public void Close() {
        if (survey.Visible) ToggleSurvey();
        Hide();
    }

    public void Refresh() {
        if (!Visible) return;
        chart.Refresh();
        RefreshDetails();
        survey.Refresh();
        centerOnPlayer.Disabled = world.Caves.Underground;
    }

    private void ToggleSurvey() {
        if (survey.Visible) {
            survey.Close();
            claimDetails.Show();
            surveyKey.Hide();
            surveyMode.Text = GeologicalSurveyPanel.Title;
        } else {
            claimDetails.Hide();
            survey.Open();
            surveyKey.Show();
            surveyMode.Text = "Land claims";
        }
    }

    private void BuyClaim() {
        if (chart.Selection is { } selection && chart.Inspected == selection.Claim) world.LandClaims.Buy(selection.Claim.Id, selection.Point);
    }

    private void RefreshDetails() {
        var claim = chart.Inspected;
        bool owned = claim != null && world.LandClaims.Owns(claim);
        bool selected = claim != null && chart.Selection?.Claim == claim;
        bool buying = selected && !owned;
        long bank = buying ? world.SpendableBankCoins : 0;
        int coins = buying ? world.SpendableBackpackCoins : 0;
        if (shown == (claim, owned, selected, bank, coins)) return;
        shown = (claim, owned, selected, bank, coins);
        claimName.Visible = owner.Visible = price.Visible = claim != null;
        claimName.Text = claim?.Name ?? "";
        owner.Text = claim == null ? "" : owned ? "Owner · Your land" : "Owner · State property";
        price.Text = claim == null ? "" : owned ? "Price · Already owned" : FormattableString.Invariant($"Price · {claim.Price:N0} coins");
        hint.Visible = claim == null || !owned && !selected;
        hint.Text = claim == null ? "Point to explored land to see the claim. Select it to keep its details open." : "Select this claim to buy it.";
        funds.Visible = buy.Visible = buying;
        if (!buying || claim == null) return;
        funds.Text = FormattableString.Invariant($"Bank · {bank:N0} coins\nBackpack · {coins:N0} coins");
        buy.Disabled = bank + coins < claim.Price;
        buy.TooltipText = buy.Disabled ? "Not enough coins in the bank and your backpack." : "Pays from the bank first, then your backpack.";
    }

    private static Button MapButton(UiKit kit, string label, string name, Action action, string help = "") {
        var button = kit.Button(label, action);
        button.Name = name;
        button.CustomMinimumSize = new Vector2(46, 42);
        button.TooltipText = help;
        return button;
    }

    private static VBoxContainer Card(VBoxContainer sidebar, StyleBox style) {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", style);
        sidebar.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 9);
        panel.AddChild(column);
        return column;
    }

    private static Control KeyRow(VBoxContainer key, Color color, string text, bool circle = false, bool filled = false) {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        key.AddChild(row);
        var swatch = new Panel { CustomMinimumSize = new Vector2(18, 18), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        swatch.AddThemeStyleboxOverride("panel", Style.Flat(circle || filled ? color : Colors.Transparent, circle ? 9 : 3, 0, filled ? Style.Enamel : color, 2));
        row.AddChild(swatch);
        row.AddChild(Style.Text(text, 17, Style.Rim));
        return row;
    }
}
