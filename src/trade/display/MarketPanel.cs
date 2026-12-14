using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Trading post panel: outgoing crates, the cart's road and the mailbox, or hiring; and Town's prices on a sign beside the panel.</summary>
public partial class MarketPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    /// <summary>How far the price sign reaches left of the panel.</summary>
    public const int SheetWidth = 420;

    protected override void Body() {
        headingTitle.Text = "Trading post";
        Tab("trade_cart", "coins", "Ship", () => memory.Hiring = false, !memory.Hiring);
        Tab("menu_crew", "hardhat", "Hire", () => memory.Hiring = true, memory.Hiring);
        PriceSheet();
        FilterButton(FiltersOpen ? Style.SlateTabSelected : Style.SlateTab, inPage: true);
        if (memory.Hiring) HireOffers();
        else Shipping();
        JobButtons();
    }

    /// <summary>A round tab in the header, lit while its page is shown.</summary>
    private void Tab(string icon, string name, string tooltip, Action action, bool active) {
        var tab = kit.HeaderButton(Icons.Of(icon), tooltip, () => { action(); Redraw(); }, active ? Style.SlateTabSelected : Style.SlateTab, name, tint: null);
        tab.CustomMinimumSize = new Vector2(44, 44);
        tab.AddThemeConstantOverride("icon_max_width", 28);
        panel.AddToHeader(tab);
    }

    private void Shipping() {
        var output = thing.Output!;
        var outbound = Well(new VBoxContainer()); outbound.AddThemeConstantOverride("separation", 8);
        outbound.AddChild(Style.WellLabel("Outbound"));
        var ship = new HBoxContainer(); ship.AddThemeConstantOverride("separation", 14); outbound.AddChild(ship);
        ship.AddChild(NewInventoryGrid(() => thing.Inventory, thing, id => moves.Stack(thing.Inventory, world.S.Backpack, id, thing), $"{StationSlots.SlotHint}\nPut a packed crate here to sell it", held => held.Stack is { Box: 0 } stack && World.CanSell(stack.Item), columns: 3));
        // Sold goods go on the cart rather than into the backpack, so the sale sounds like its largest stack being loaded.
        var sell = kit.Button("Sell goods", () => { var load = thing.Inventory.Items.Keys.Where(World.IsCrate).OrderByDescending(id => thing.Inventory[id]).FirstOrDefault(); if (world.Sell(thing) && load != null) kit.Sounds.Play(Sounds.ForItem(load)); });
        sell.Name = "sell"; sell.TooltipText = "Send the cart to Town with these crates";
        sell.CustomMinimumSize = new Vector2(0, 56); sell.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; sell.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        Style.SkinPill(sell, Style.Brick);
        ship.AddChild(sell);
        var auto = new CheckBox { Text = "Send when full", ButtonPressed = thing.AutoSell, FocusMode = Control.FocusModeEnum.None, Name = "auto_sell", TooltipText = "Send the cart by itself once every slot holds a crate" };
        Style.InkCheck(auto);
        live.Tick(auto, () => thing.AutoSell, on => world.SetAutoSell(thing, on));
        outbound.AddChild(auto);
        var revenue = Style.Text("", 14, Style.Ink); outbound.AddChild(revenue);
        live.Watch(() => world.OutboundCrates(thing), _ => {
            int value = SaleWorth();
            revenue.Text = value > 0 ? $"Approximate revenue: {value}" : "";
            revenue.Visible = value > 0;
        });
        Road();
        var inbound = Well(new VBoxContainer { Name = "inbound" }); inbound.AddThemeConstantOverride("separation", 8);
        inbound.AddChild(Style.WellLabel("Inbound"));
        var mail = new HBoxContainer(); mail.AddThemeConstantOverride("separation", 14); inbound.AddChild(mail);
        var mailbox = Style.Icon(Icons.Of("mailbox"), 30); mailbox.MouseFilter = Control.MouseFilterEnum.Pass; mailbox.TooltipText = "Mailbox: what the cart brought back · click to take"; mail.AddChild(mailbox);
        mail.AddChild(NewInventoryGrid(() => output, thing, id => moves.Stack(output, world.S.Backpack, id, thing), StationSlots.SlotHint, _ => false, columns: 5));
        BagGrid(id => { if (World.CanSell(id)) moves.Stack(world.S.Backpack, thing.Inventory, id, thing); else kit.Notify("Pack goods in a crate to send them to Town."); }, "Shift or Ctrl: put a packed crate on the cart", wanted: World.CanSell);
    }

    /// <summary>What the crates waiting at the post would fetch at the last known prices.</summary>
    private int SaleWorth() {
        var crates = thing.Inventory.Items.Keys.Where(World.CanSell).ToList();
        return (int)world.SaleValue(World.Contents(thing.Inventory, crates), crates.Count, world.KnownPrice);
    }

    /// <summary>The road to Town with every cart from this post drawn where it is.</summary>
    private void Road() {
        var strip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Pass }; strip.AddThemeStyleboxOverride("panel", Style.Round(Style.Line, 22).Item1); AddChild(strip);
        var pad = new MarginContainer(); pad.AddThemeConstantOverride("margin_left", 12); pad.AddThemeConstantOverride("margin_right", 12); pad.AddThemeConstantOverride("margin_top", 6); pad.AddThemeConstantOverride("margin_bottom", 6);
        strip.AddChild(pad);
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10); pad.AddChild(row);
        row.AddChild(Style.Icon(Icons.Of("signpost"), 26));
        var road = new CartRoad { Name = "cart", Cart = Icons.Of("trade_cart"), CustomMinimumSize = new Vector2(0, 30), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        row.AddChild(road);
        row.AddChild(Style.Glyph("line_town", 26, Style.Rim));
        var left = Style.Heading("", 15); left.CustomMinimumSize = new Vector2(48, 0); left.HorizontalAlignment = HorizontalAlignment.Right; row.AddChild(left);
        // Redrawn only when a cart moves a whole pixel's worth, and the time when the seconds left change.
        // A trip is as long as the walk to the ferry and the crossing take, so the time left is an estimate.
        int seconds = -1;
        live.Watch(() => {
            road.Trips.Clear();
            float soonest = float.PositiveInfinity; int moved = 0;
            foreach (var o in world.Orders) {
                if (o.Signpost != thing.Id) continue;
                float left = world.Carts.SecondsLeft(o), trip = o.Elapsed / Math.Max(.001f, o.Elapsed + left);
                road.Trips.Add(trip); moved += (int)(trip * 400);
                soonest = Math.Min(soonest, left);
            }
            seconds = float.IsInfinity(soonest) ? -1 : (int)MathF.Ceiling(soonest);
            return moved;
        }, _ => road.QueueRedraw());
        live.Watch(() => seconds, away => { left.Text = away < 0 ? "" : $"~{away} s"; road.TooltipText = away < 0 ? "No carts on the road." : $"Cart back in about {away} s"; });
    }

    private void HireOffers() {
        var heading = Style.Heading("Hire a worker", 19); heading.Name = "hire_heading"; AddChild(heading);
        var tiers = Row(); tiers.AddThemeConstantOverride("separation", 6);
        foreach (var choice in Enum.GetValues<WorkerTier>()) {
            var tier = kit.Button(choice.ToString(), () => { memory.HiringTier = choice; Redraw(); });
            tier.Name = $"hire_tier_{choice.ToString().ToLowerInvariant()}";
            tier.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var look = choice == memory.HiringTier ? Style.SlateTabSelected : Style.SlateTab;
            Style.Skin(tier, look.Normal, look.Hover);
            tiers.AddChild(tier);
        }
        var selected = memory.HiringTier;
        AddLabel(selected switch {
            WorkerTier.Faster => "Walks and works faster.",
            WorkerTier.Skilled => "Standard pace. Can do specialist jobs.",
            _ => "Standard walking and working pace."
        }, 13, Style.Beige);
        foreach (var offer in world.Data.HireOffers) {
            var hire = kit.Button($"{selected}\n{offer.Wage:0} coins/day.\n{offer.Upfront:0} coins downpayment.", () => world.Hire(thing, offer, selected));
            hire.Name = $"hire_{offer.Upfront:0}"; hire.Icon = Icons.Of("hardhat"); hire.ExpandIcon = true; hire.AddThemeConstantOverride("icon_max_width", 28);
            hire.CustomMinimumSize = new Vector2(0, 76); hire.Alignment = HorizontalAlignment.Left;
            hire.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            hire.TooltipText = "Paid from the bank first, then your backpack.";
            AddChild(hire);
        }
        AddLabel("Hiring and wages come out of the bank first, then your backpack. Wages are paid at dawn. Unpaid workers strike.", 13, Style.Beige);
    }

    /// <summary>Prices as last heard from Town, on an enamel shop sign beside the panel; buying is always at the current price.</summary>
    private void PriceSheet() {
        var board = panel.SideBoard(Style.Sign, SheetWidth - 56);
        var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 8); board.AddChild(top);
        top.AddChild(Style.Icon(Icons.Of("prices"), 26));
        var title = Style.Text("Town prices", 19, Style.Ink, Style.Head); title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; top.AddChild(title);
        var age = Style.Pill("", Style.Tag(Style.Mustard), Style.Line, 12); top.AddChild(age);
        live.Watch(() => world.PriceAge, days => age.Text = days == 0 ? "today" : days == 1 ? "yesterday" : $"{days} days old");
        var fetch = kit.Button("→", () => world.FetchPrices(thing)); fetch.Name = "fetch"; fetch.Icon = Icons.Of("hardhat_illustration"); fetch.ExpandIcon = true; fetch.CustomMinimumSize = new Vector2(64, 32);
        fetch.AddThemeConstantOverride("icon_max_width", 18); Style.SkinPill(fetch, Style.Enamel);
        top.AddChild(fetch);
        live.Watch(() => world.FetchBlock(thing), blocked => {
            fetch.Disabled = blocked != null; fetch.TooltipText = blocked ?? "The worker managing deliveries takes the ferry to Town and back with fresh prices.";
        });
        board.AddChild(new ColorRect { Color = Style.Enamel, CustomMinimumSize = new Vector2(0, 3) });
        var headerMargin = new MarginContainer(); board.AddChild(headerMargin);
        var header = new HBoxContainer(); header.AddThemeConstantOverride("separation", 6); headerMargin.AddChild(header);
        header.AddChild(new Control { CustomMinimumSize = new Vector2(GoodsColumn, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        foreach (string column in new[] { "Sell price", "Buy price" }) { var cell = Style.Text(column, 13, Style.Tan); cell.CustomMinimumSize = new Vector2(PriceColumn, 0); cell.HorizontalAlignment = HorizontalAlignment.Center; header.AddChild(cell); }
        var rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sheetScroll = new ScrollContainer { Name = "price_rows", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        string? schematicToShow = memory.SchematicToShow;
        memory.SchematicToShow = null;
        sheetScroll.AddChild(rows); board.AddChild(sheetScroll); panel.ShowSheetRows(sheetScroll, rows, 110, keepScroll: schematicToShow == null);
        headerMargin.AddThemeConstantOverride("margin_right", (int)MathF.Ceiling(sheetScroll.GetVScrollBar().GetCombinedMinimumSize().X));
        var tools = PriceSection(rows, "Tools");
        var goods = PriceSection(rows, "Goods");
        var schematics = PriceSection(rows, "Schematics");
        var empty = Style.Text("No schematics available.", 14, Style.Tan); empty.Name = "schematics_empty"; schematics.AddChild(empty);
        int visibleSchematics = 0;
        foreach (var (id, trade) in world.Data.Market.Goods) {
            bool schematic = trade.SchematicGoal.HasValue;
            var row = PriceRow(id, trade);
            var section = schematic ? schematics : world.Data.Items[id].Tool != "" ? tools : goods;
            section.AddChild(row);
            if (!schematic) continue;
            row.Hide();
            live.Watch(() => world.CanBuy(id), available => {
                if (row.Visible == available) return;
                row.Visible = available;
                visibleSchematics += available ? 1 : -1;
                empty.Visible = visibleSchematics == 0;
            });
            if (id == schematicToShow) RevealListing(sheetScroll, row);
        }
    }

    private async void RevealListing(ScrollContainer sheet, Control row) {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(sheet) && IsInstanceValid(row) && row.IsVisibleInTree()) sheet.EnsureControlVisible(row);
    }

    /// <summary>A heading and the prices it shows or hides, with the player's choice kept when the page is redrawn.</summary>
    private VBoxContainer PriceSection(VBoxContainer sheet, string title) {
        var rows = new VBoxContainer { Visible = !memory.ClosedPriceSections.Contains(title) };
        rows.AddThemeConstantOverride("separation", 0);
        var heading = kit.Button(title, () => {
            rows.Visible = memory.ClosedPriceSections.Remove(title);
            if (!rows.Visible) memory.ClosedPriceSections.Add(title);
        });
        heading.Name = $"price_section_{title.ToLowerInvariant()}";
        heading.Alignment = HorizontalAlignment.Left;
        heading.ExpandIcon = true;
        heading.CustomMinimumSize = new Vector2(0, 32);
        heading.AddThemeConstantOverride("icon_max_width", 14);
        heading.AddThemeFontOverride("font", Style.Head);
        Style.Skin(heading, Style.OutlinePill, Style.OutlinePillHover);
        Style.InkText(heading);
        heading.AddThemeColorOverride("icon_normal_color", Style.Ink);
        heading.AddThemeColorOverride("icon_hover_color", Style.Ink);
        heading.AddThemeColorOverride("icon_pressed_color", Style.Ink);
        void UpdateIcon() => heading.Icon = Icons.Of(Style.DisclosureGlyph(rows.Visible));
        rows.VisibilityChanged += UpdateIcon;
        UpdateIcon();
        sheet.AddChild(heading);
        sheet.AddChild(rows);
        return rows;
    }

    private ItemTooltipRow PriceRow(string id, TradeDef trade) {
        bool schematic = trade.SchematicGoal.HasValue;
        int lotSize = world.Lot(id);
        string lotStatus = lotSize > 1 ? $"{lotSize} per crate" : "";
        var row = new ItemTooltipRow { CustomMinimumSize = new Vector2(0, 40), MouseFilter = Control.MouseFilterEnum.Pass };
        ItemTooltip.SetPreview(row, world.Data, id, status: lotStatus);
        row.AddThemeConstantOverride("separation", 6);
        // Goods sold by the crate show its size beside the icon, so every row keeps the same height and columns.
        var goods = new HBoxContainer { CustomMinimumSize = new Vector2(GoodsColumn, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        goods.AddThemeConstantOverride("separation", 2);
        row.AddChild(goods);
        var item = new ItemSlot {
            Name = $"price_item_{id}",
            Icon = Icons.Of(id),
            ExpandIcon = true,
            CustomMinimumSize = new Vector2(32, 32),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            IconAlignment = HorizontalAlignment.Center,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        Style.Skin(item, Style.None, Style.None);
        kit.LinkRecipeMap(item, () => id);
        ItemTooltip.SetPreview(item, world.Data, id, status: lotStatus, controls: RecipeMap.AltClickHint);
        goods.AddChild(item);
        if (schematic) {
            var title = Style.Text(world.Data.Name(id), 15, Style.Ink, Style.Head, wrap: true);
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            title.VerticalAlignment = VerticalAlignment.Center;
            goods.AddChild(title);
        }
        if (lotSize > 1) { var lot = Style.Text($"×{lotSize}", 13, Style.Tan, Style.Head); lot.VerticalAlignment = VerticalAlignment.Center; goods.AddChild(lot); }
        if (trade.Sells != null) {
            var sellColumn = new HBoxContainer { CustomMinimumSize = new Vector2(PriceColumn, 0), Alignment = BoxContainer.AlignmentMode.Center }; sellColumn.AddThemeConstantOverride("separation", 4); row.AddChild(sellColumn);
            var sellPrice = Style.Text("", 17, Style.Ink, Style.Head); sellPrice.CustomMinimumSize = new Vector2(40, 0); sellPrice.HorizontalAlignment = HorizontalAlignment.Right; sellColumn.AddChild(sellPrice);
            var trend = Style.Text("", 18, Style.Brick, Style.Head); trend.CustomMinimumSize = new Vector2(20, 0); trend.HorizontalAlignment = HorizontalAlignment.Center; sellColumn.AddChild(trend);
            live.Watch(() => (int)MathF.Round(world.KnownPrice(id) * 10), tenths => {
                float known = world.KnownPrice(id), full = trade.Price;
                sellPrice.Text = $"{tenths / 10}.{tenths % 10}";
                // Below its full price Town has had its fill; the arrow shows which way the price stands.
                trend.Text = known < full * .99f ? "↘" : known > full * 1.01f ? "↗" : "";
                trend.AddThemeColorOverride("font_color", known < full ? Style.Brick : Style.Rise);
            });
        }
        var buySlot = new CenterContainer { CustomMinimumSize = new Vector2(PriceColumn, 36) }; row.AddChild(buySlot);
        if (!trade.Buys.HasValue) return row;
        int price = world.LotPrice(id);
        var buy = new ItemSlot {
            Name = $"buy_{id}",
            Text = price.ToString(),
            Icon = Icons.Of(Inventory.Coins),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Right,
            CustomMinimumSize = new Vector2(80, 30),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        buy.Pressed += () => kit.Run(() => world.Buy(thing, id, ItemMoves.All ? 5 : 1));
        buy.AddThemeConstantOverride("icon_max_width", 16); Style.SkinPill(buy, Style.Brick);
        buy.AddThemeFontOverride("font", Style.Bold); buy.AddThemeFontSizeOverride("font_size", 14);
        bool crate = lotSize > 1;
        string priceStatus = crate ? $"{price} coins · {lotStatus}" : $"{price} coins";
        string bulkPurchase = crate ? "Buy 5 crates" : "Buy 5";
        string delivery = crate ? "Crates arrive in the mailbox." : schematic ? "Schematics arrive in the mailbox." : "Goods arrive in the mailbox.";
        TooltipTemplate.Set(buy, world.Data.Name(id), priceStatus, details: delivery,
            shortcuts: [new("", crate ? "Buy 1 crate" : "Buy 1"), new("Shift", bulkPurchase), new("Ctrl", bulkPurchase)]);
        buySlot.AddChild(buy);
        return row;
    }

    private const float PriceColumn = 104;
    /// <summary>Room for a good's icon and the size of the crate it comes in.</summary>
    private const float GoodsColumn = 64;
}
