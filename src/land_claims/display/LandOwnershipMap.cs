using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The settlement's full-screen Land ownership map and details for the claim under the pointer.</summary>
public partial class LandOwnershipMap : Control {
    public const string Title = "Land ownership";
    private readonly World world;
    private readonly LandOwnershipChart chart;
    private readonly Label claimName, owner, price, guidance, funds;
    private readonly Button buy;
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
        var title = Style.Heading(Title, 30);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(title);
        header.AddChild(kit.HeaderButton("close", "Close · Esc", Close, Style.CloseRound, "land_ownership_close"));

        const int gap = 14, detailsWidth = 246;
        var body = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", gap);
        column.AddChild(body);
        chart = new LandOwnershipChart(world, RefreshDetails);
        body.AddChild(chart);
        var sidebar = new PanelContainer { CustomMinimumSize = new Vector2(detailsWidth, 110), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        sidebar.AddThemeStyleboxOverride("panel", Style.Well);
        body.AddChild(sidebar);
        var details = new VBoxContainer();
        details.AddThemeConstantOverride("separation", 6);
        sidebar.AddChild(details);
        claimName = Style.Text("", 22, Style.Ink, Style.Head, wrap: true);
        owner = Style.Text("", 16, Style.Ink);
        price = Style.Text("", 16, Style.Ink);
        guidance = Style.Text("Select this claim to buy it.", 15, Style.Ink, wrap: true);
        funds = Style.Text("", 15, Style.Ink, wrap: true);
        foreach (var row in new[] { claimName, owner, price, guidance, funds }) details.AddChild(row);
        owner.Name = "land_claim_owner";
        price.Name = "land_claim_price";
        buy = kit.Button("Buy claim", BuyClaim);
        buy.Name = "buy_land_claim";
        details.AddChild(buy);
        RefreshDetails();
        body.Resized += () => chart.Fit(body.Size - new Vector2(detailsWidth + gap, 0));

        kit.HoldWhile(() => Visible);
        kit.World.Replaced += Close;
    }

    public void Open() {
        Show();
        Refresh();
    }

    public void Close() { Hide(); chart.ClearSelection(); }

    public void Refresh() {
        if (!Visible) return;
        chart.Refresh();
        RefreshDetails();
    }

    private void BuyClaim() {
        if (chart.Selection is { } selection && chart.ShownClaim == selection.Claim) world.LandClaims.Buy(selection.Claim.Id, selection.Point);
    }

    private void RefreshDetails() {
        var claim = chart.ShownClaim;
        bool owned = claim != null && world.LandClaims.Owns(claim);
        bool selected = claim != null && chart.Selection?.Claim == claim;
        bool buying = selected && !owned;
        long bank = buying ? world.SpendableBankCoins : 0;
        int coins = buying ? world.SpendableBackpackCoins : 0;
        if (shown == (claim, owned, selected, bank, coins)) return;
        shown = (claim, owned, selected, bank, coins);
        claimName.Text = claim?.Name ?? "Point to a claim";
        owner.Visible = price.Visible = claim != null;
        owner.Text = claim == null ? "" : owned ? "Owner · Your land" : "Owner · State property";
        price.Text = claim == null ? "" : owned ? "Price · Already owned" : FormattableString.Invariant($"Price · {claim.Price:N0} coins");
        guidance.Visible = claim != null && !owned && !selected;
        funds.Visible = buy.Visible = buying;
        if (!buying || claim == null) return;
        funds.Text = FormattableString.Invariant($"Bank · {bank:N0} coins\nBackpack · {coins:N0} coins");
        buy.Disabled = bank + coins < claim.Price;
        buy.TooltipText = buy.Disabled ? "Not enough coins in the bank and your backpack." : "Pays from the bank first, then your backpack.";
    }
}
