using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The settlement's full-screen Land ownership map and details for the claim under the pointer.</summary>
public partial class LandOwnershipMap : Control {
    public const string Title = "Land ownership";
    private readonly LandOwnershipChart chart;
    private readonly Label claimName, owner, price;
    private readonly VBoxContainer claimDetails;
    private readonly GeologicalSurveyPanel survey;
    private readonly Button surveyMode;

    public LandOwnershipMap(UiKit kit) {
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
        var title = Style.Heading(Title, 30);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        surveyMode = kit.Button(GeologicalSurveyPanel.Title, ToggleSurvey);
        surveyMode.Name = "geological_survey";
        header.AddChild(surveyMode);
        header.AddChild(kit.HeaderButton("close", "Close · Esc", Close, Style.CloseRound, "land_ownership_close"));

        const int gap = 14, detailsWidth = 280;
        var body = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", gap);
        column.AddChild(body);
        chart = new LandOwnershipChart(kit.World, ShowClaim);
        body.AddChild(chart);
        var sidebar = new PanelContainer { CustomMinimumSize = new Vector2(detailsWidth, 110), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        sidebar.AddThemeStyleboxOverride("panel", Style.Well);
        body.AddChild(sidebar);
        var details = new VBoxContainer();
        details.AddThemeConstantOverride("separation", 6);
        sidebar.AddChild(details);
        claimDetails = new VBoxContainer();
        claimDetails.AddThemeConstantOverride("separation", 6);
        details.AddChild(claimDetails);
        survey = new GeologicalSurveyPanel(kit, chart);
        details.AddChild(survey);
        claimName = Style.Text("", 22, Style.Ink, Style.Head, wrap: true);
        owner = Style.Text("", 16, Style.Ink);
        price = Style.Text("", 16, Style.Ink);
        foreach (var row in new[] { claimName, owner, price }) claimDetails.AddChild(row);
        owner.Name = "land_claim_owner";
        price.Name = "land_claim_price";
        ShowClaim(null, false);
        body.Resized += () => chart.Fit(body.Size - new Vector2(detailsWidth + gap, 0));

        kit.HoldWhile(() => Visible);
        kit.World.Replaced += Close;
    }

    public void Open() {
        Show();
        chart.Refresh();
    }

    public void Close() {
        Hide();
        if (survey.Visible) ToggleSurvey();
    }

    public void Refresh() {
        if (!Visible) return;
        chart.Refresh();
        survey.Refresh();
    }

    private void ToggleSurvey() {
        if (survey.Visible) {
            survey.Close();
            claimDetails.Show();
            surveyMode.Text = GeologicalSurveyPanel.Title;
        } else {
            claimDetails.Hide();
            survey.Open();
            surveyMode.Text = "Land claims";
        }
    }

    private void ShowClaim(LandClaim? claim, bool owned) {
        claimName.Text = claim?.Name ?? "Point to a claim";
        owner.Visible = price.Visible = claim != null;
        owner.Text = claim == null ? "" : owned ? "Owner · Your land" : "Owner · State property";
        price.Text = claim == null ? "" : owned ? "Price · Already owned" : FormattableString.Invariant($"Price · {claim.Price:N0} coins");
    }
}
