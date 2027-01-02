using System.Collections.Generic;
using System.Linq;

namespace ChopChopMeow;

/// <summary>How much the recipe map shows of an entry.</summary>
public enum MapState { Undiscovered, NotMade, Made }

/// <summary>
/// Which recipe map entries the settlement knows: what it has made or built, and what the player can see elsewhere,
/// along with everything needed to make it.
/// The player sees the building plans they know, everything made by hand in the crafting menu, what built stations
/// make, what they hold, the resources the settlement has seen and what the goals in the Goal Log name.
/// </summary>
public sealed class MapDiscovery {
    private readonly World world;
    /// <summary>The chains of plans available from the start, of visible hand recipes and of the tunnel once found.</summary>
    private readonly HashSet<string> alwaysShown = new(), tunnelMaterials = new();
    /// <summary>For each entry, the items whose chain holds it, so it shows once any of them shows.</summary>
    private readonly Dictionary<string, List<string>> shownWith = new();
    /// <summary>The goals that name each item.</summary>
    private readonly Dictionary<string, List<GoalId>> namedBy = new();
    /// <summary>The items gathered from what the settlement has seen, as <see cref="ReadSeen"/> last found them.</summary>
    private readonly HashSet<string> seen = new();
    private bool sandSeen, firebugLanternSeen;

    public MapDiscovery(World world) {
        this.world = world;
        var data = world.Data;
        foreach (var (kind, building) in data.Buildings)
            if (building.Schematic != null || kind == ThingKind.SteelSupport) TrackChain(kind.Id());
            else AddChain(kind.Id(), kind == ThingKind.Tunnel ? tunnelMaterials : alwaysShown);
        foreach (var recipe in data.Recipes.Values) if ((recipe.Station == null || recipe.Hand) && !recipe.Hidden) AddChain(recipe.Output, alwaysShown);
        foreach (string item in data.MapItems) TrackChain(item);
        foreach (var goal in Goals.Entries)
            foreach (string item in goal.Items) {
                if (!namedBy.TryGetValue(item, out var goals)) namedBy[item] = goals = new();
                goals.Add(goal.Id);
            }
    }

    /// <summary>
    /// Whether the settlement has made the entry, the player can see it or something it goes into, or it is still to
    /// discover.
    /// </summary>
    public MapState Of(string item) {
        if (world.Data.TryBuilding(item, out var kind) && world.Construction.PlanUnavailable(kind) != null)
            return MapState.Undiscovered;
        if (item == ThingKind.Tunnel.Id()) return world.Goals.Status(GoalId.BuildTunnel) switch {
            GoalStatus.Hidden => MapState.Undiscovered,
            GoalStatus.Completed => MapState.Made,
            _ => MapState.NotMade
        };
        if (Made(item)) return MapState.Made;
        if (world.Data.Castings.ContainsKey(item)) return Shown(item) ? MapState.NotMade : MapState.Undiscovered;
        if (alwaysShown.Contains(item) || tunnelMaterials.Contains(item) && world.Reached(TunnelProject.Discovery)) return MapState.NotMade;
        if (!shownWith.TryGetValue(item, out var roots)) return MapState.Undiscovered;
        foreach (string root in roots) if (Shown(root)) return MapState.NotMade;
        return MapState.Undiscovered;
    }

    /// <summary>Building plans count as made once built, and items once had.</summary>
    private bool Made(string item) => item == Lanterns.FirebugLantern ? firebugLanternSeen || world.Reached(item)
        : item == ThingKind.SteelSupport.Id() ? world.Reached(MineSteelSupports.FirstFitted)
        : world.Data.IsBuilding(item) ? world.Reached(item) : (world.Data.Items.ContainsKey(item) || world.Data.Castings.ContainsKey(item)) && world.Had(item);

    /// <summary>
    /// Whether the player sees an item: a built station makes it, they hold it, the settlement has seen where it is
    /// gathered, or a goal in the Goal Log names it. A form that appears only on the map shows with its base item.
    /// A hidden recipe's product shows only once held, or once what it is made from has been made or shows.
    /// </summary>
    private bool Shown(string item) {
        var data = world.Data;
        if (data.TryBuilding(item, out var kind) && data.Buildings[kind].Schematic != null) return world.Construction.PlanKnown(kind);
        if (data.Castings.ContainsKey(item)) return world.Reached(ThingKind.IndustrialCokeFurnace.Id());
        if (data.Sources.TryGetValue(item, out var source) && source.MapName != null) {
            string baseItem = source.From[0];
            return Made(baseItem) || Shown(baseItem);
        }
        var recipe = data.RecipeOf(item);
        foreach (string held in world.Me.Backpack.Items.Keys) if (world.Data.MapEntryOf(held) == item) return true;
        if (recipe is { Hidden: true }) {
            foreach (string input in recipe.Inputs.Keys) return Made(input) || Shown(world.Data.MapEntryOf(input));
            return false;
        }
        if (recipe?.Station is ThingKind station && world.Reached(station.Id())) return true;
        if (seen.Contains(item)) return true;
        if (namedBy.TryGetValue(item, out var goals))
            foreach (var goal in goals) if (world.Goals.Status(goal) != GoalStatus.Hidden) return true;
        return false;
    }

    /// <summary>
    /// Reads the items of everything the settlement remembers seeing, of the things in sight it does not remember such
    /// as firebugs, and the beach's sand once explored ground holds some.
    /// The recipe map reads them as it opens, so what is first seen while it is open shows the next time it opens.
    /// </summary>
    public void ReadSeen() {
        seen.Clear();
        foreach (var memory in world.S.Remembered.Values) AddSeen(memory.Kind);
        var backpack = world.Me.Backpack;
        firebugLanternSeen = backpack.Items.Keys.Any(item => Lanterns.IsItem(item) && Lanterns.BugCount(backpack, item) > 0);
        foreach (var thing in world.S.Things) {
            if (!thing.TakesGround && world.Sees(thing.Pos)) AddSeen(thing.Kind);
            if (thing.Kind == ThingKind.Lantern && Lanterns.BugCount(thing.Lantern) > 0
                && (thing.CaveFloor != null ? world.Caves.Sees(thing) : world.Sees(thing.Pos))) firebugLanternSeen = true;
        }
        for (int tile = 0; !sandSeen && tile < world.S.Explored.Length; tile++)
            sandSeen = world.S.Explored[tile] != 0 && Beach.IsSand(Beach.Position(tile));
        if (sandSeen) seen.Add(Beach.Sand);
        // The caves keep no memory of what was seen in them, so the world notes the first saltpeter a player sees.
        if (world.Reached(Saltpeter.Seen)) seen.Add(Saltpeter.Item);
    }

    private void AddSeen(ThingKind kind) {
        if (GatherRules.Of(kind) is GatherRule rule) seen.Add(world.Data.MapEntryOf(rule.Item));
    }

    /// <summary>Shows an entry's requirements when the entry itself is discovered.</summary>
    private void TrackChain(string item) {
        var chain = new HashSet<string>();
        AddChain(item, chain);
        foreach (string entry in chain) {
            if (!shownWith.TryGetValue(entry, out var roots)) shownWith[entry] = roots = new();
            roots.Add(item);
        }
    }

    /// <summary>
    /// Adds an entry and, followed all the way down, the build cost, ingredients, fuels and tool it takes.
    /// </summary>
    private void AddChain(string item, HashSet<string> chain) {
        var data = world.Data;
        item = data.MapEntryOf(item);
        if (!chain.Add(item)) return;
        if (data.TryBuilding(item, out var kind)) {
            foreach (string material in MapBuilding.Of(data, kind).Materials.Keys) AddChain(material, chain);
            return;
        }
        if (data.RecipeOf(item) is not RecipeDef recipe) {
            var source = data.Sources[item];
            foreach (string from in source.From) AddChain(from, chain);
            foreach (string also in source.Also) AddChain(also, chain);
            return;
        }
        foreach (string input in recipe.Inputs.Keys) AddChain(input, chain);
        foreach (string fuel in recipe.Fuels) AddChain(fuel, chain);
        if (recipe.Tool != "") AddChain(data.PlainestTool(recipe.Tool, recipe.Tier, recipe.Station), chain);
    }
}
