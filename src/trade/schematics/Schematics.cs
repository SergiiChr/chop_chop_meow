namespace ChopChopMeow;

/// <summary>Town orders bring books that a player can read to teach the whole settlement their plans.</summary>
internal sealed class Schematics(World world) {
    internal const string MetalworkingBook = "metalworking_book";
    internal const string SteamTechnologyBook = "steam_technology_book";
    internal const string ForbiddenSteamDiscoveries = "forbidden_steam_discoveries";
    internal const string SteamTechnologyRead = "read:" + SteamTechnologyBook;
    private const string SteamTechnology = "steam_technology_revealed";
    private const string ForbiddenSteamDiscoveriesReveal = "forbidden_steam_discoveries_revealed";
    private const string TimberLimit = "mine_timber_limit";

    /// <summary>Called by the mine that opens the steel-support goal at the timber limit.</summary>
    internal void ReachTimberLimit() {
        if (!world.Remote) world.S.Milestones.Add(TimberLimit);
    }

    internal bool MetalworkingRevealed => world.Reached(TimberLimit);
    internal bool SteamTechnologyRevealed => world.Reached(SteamTechnology);

    /// <summary>Opens the Steam technology goal and its Town listing when progression reaches the book's milestone.</summary>
    internal void RevealSteamTechnology() {
        if (!world.Remote) world.S.Milestones.Add(SteamTechnology);
    }

    internal bool ForbiddenSteamDiscoveriesRevealed => world.Reached(ForbiddenSteamDiscoveriesReveal);

    /// <summary>Opens the Town listing and Goal Log entry at the progression system's chosen reveal.</summary>
    internal void RevealForbiddenSteamDiscoveries() {
        if (!world.Remote) world.S.Milestones.Add(ForbiddenSteamDiscoveriesReveal);
    }

    internal bool Delivered(string book) => world.HadItself(book);

    internal bool Ordered(string book) {
        if (Delivered(book)) return true;
        foreach (var order in world.Orders)
            if (order.Buying && order.Goods.ContainsKey(book)) return true;
        return false;
    }

    internal static string ReadMilestone(string item) => item switch {
        MetalworkingBook => "read:" + MetalworkingBook,
        SteamTechnologyBook => SteamTechnologyRead,
        ForbiddenSteamDiscoveries => "read:" + ForbiddenSteamDiscoveries,
        _ => $"read:{item}"
    };
    internal bool Knows(string? book) => book == null || HasRead(book);
    internal bool HasRead(string item) => world.Reached(ReadMilestone(item));
    internal bool CanRead(string item) => world.Data.Market.Goods.TryGetValue(item, out var trade) && trade.SchematicGoal.HasValue
        && world.HadItself(item) && world.Backpack[item] > 0 && !HasRead(item);

    internal void Read(string item) {
        if (!CanRead(item) || world.Busy() || world.Forwarded(Verb.ReadSchematic, item: item)) return;
        world.S.Milestones.Add(ReadMilestone(item));
        world.Play("page_turn", world.Player);
        world.SayToAll($"{world.Data.Name(item)} read. The settlement learned its plans.");
    }
}
