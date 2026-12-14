using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the order and report for the survey zone selected on the Land ownership map.</summary>
internal partial class GeologicalSurveyPanel : VBoxContainer {
    internal const string Title = "Geological survey";

    private readonly World world;
    private readonly LandOwnershipChart chart;
    private readonly Label zoneName, status;
    private readonly Button order;
    private readonly VBoxContainer report;
    private Vector2? selectedPoint;
    private (int Zone, GeologicalSurveyOrder? Order, GeologicalSurveyOrder? Pending, int? Price, bool CanPay)? shown;

    internal GeologicalSurveyPanel(UiKit kit, LandOwnershipChart chart) {
        world = kit.World;
        this.chart = chart;
        Name = "geological_survey_panel";
        Visible = false;
        AddThemeConstantOverride("separation", 9);
        zoneName = Style.Text("", 22, Style.Ink, Style.Head, wrap: true);
        status = Style.Text("", 16, Style.Ink, wrap: true);
        status.Name = "geological_survey_status";
        order = kit.Button("", () => {
            if (selectedPoint is Vector2 point && shown?.Price is int price) world.GeologicalSurveys.Order(point, price);
        });
        order.Name = "order_geological_survey";
        report = new VBoxContainer { Name = "geological_survey_report" };
        report.AddThemeConstantOverride("separation", 12);
        AddChild(zoneName);
        AddChild(status);
        AddChild(order);
        AddChild(report);
        chart.SelectedForSurvey += Select;
    }

    internal void Open() {
        Show();
        chart.Surveying = true;
        Refresh();
    }

    internal void Close() {
        Hide();
        chart.Surveying = false;
        selectedPoint = null;
        shown = null;
        chart.ShowSurvey(null, []);
    }

    private void Select(Vector2 point) {
        selectedPoint = point;
        Refresh();
    }

    internal void Refresh() {
        if (!Visible) return;
        var zone = selectedPoint is Vector2 point ? SurveyZone.At(point) : null;
        int id = zone?.Id ?? -1;
        var surveys = world.GeologicalSurveys;
        var current = surveys.At(id);
        var pending = surveys.Pending;
        var price = surveys.Price;
        bool canOrder = zone != null && current == null && pending == null && price != null;
        var state = (Zone: id, Order: current, Pending: pending, Price: price, CanPay: canOrder && world.SpendableBankCoins + world.SpendableBackpackCoins >= price.GetValueOrDefault());
        if (shown == state) return;
        shown = state;
        order.Visible = canOrder;
        order.Disabled = !state.CanPay;
        if (order.Visible) order.Text = FormattableString.Invariant($"Order survey · {state.Price:N0} coins");

        foreach (var row in report.GetChildren()) { report.RemoveChild(row); row.QueueFree(); }
        var sites = state.Order is { Published: true } ? surveys.Report(id) : [];
        chart.ShowSurvey(zone, sites);
        zoneName.Text = zone is SurveyZone chosen ? $"{chosen.Claim.Name} · Zone {chosen.Quarter + 1}" : Title;
        status.Text = state.Order switch {
            { Published: true } when sites.Length == 0 => "Report ready. No mine sites in this zone.",
            { Published: true } => "Report ready. Maximum recoverable ore at each mine site.",
            { Published: false } => "Survey ordered. Report pending.",
            _ when zone == null => "Select a survey zone on explored ground.",
            _ when state.Pending != null => "A survey is already pending in another zone.",
            _ when state.Price == null => "Survey orders are unavailable.",
            _ when !state.CanPay => GeologicalSurveys.InsufficientCoins,
            _ => "The survey is paid from the bank, then from your backpack."
        };
        for (int i = 0; i < sites.Length; i++) {
            var site = new VBoxContainer();
            report.AddChild(site);
            site.AddChild(Style.Text($"Mine site {i + 1}", 17, Style.Ink, Style.Head));
            foreach (var (item, amount) in sites[i].Reserve) {
                var resource = new HBoxContainer();
                resource.AddChild(Style.Icon(Icons.Of(item), 23));
                resource.AddChild(Style.Text(FormattableString.Invariant($"{world.Data.Name(item)} · {amount:N0}"), 16, Style.Ink));
                site.AddChild(resource);
            }
        }
    }
}
