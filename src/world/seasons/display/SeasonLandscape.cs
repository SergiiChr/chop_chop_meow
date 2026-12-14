using Godot;

namespace ChopChopMeow;

public partial class WorldView {
    private sealed record SeasonLook(Vector3 GrassTint, Color Oak, Color Birch, Color Spruce, Color Ground);
    private static readonly SeasonLook SpringLook = new(new Vector3(1.02f, 1.15f, .9f),
        new Color("94b85a") with { A = .65f }, new Color("afc97b") with { A = .7f }, Colors.Transparent, new Color("879c69"));
    private static readonly SeasonLook SummerLook = new(new Vector3(.75f, .98f, .63f),
        new Color("4b803b") with { A = .65f }, new Color("709c4b") with { A = .7f }, Colors.Transparent, new Color("718751"));
    private static readonly SeasonLook AutumnLook = new(new Vector3(1.52f, .81f, .49f),
        new Color("be632c") with { A = .95f }, new Color("e6b94c") with { A = .96f }, Colors.Transparent, new Color("ae925e"));
    private static readonly SeasonLook WinterLook = new(new Vector3(1.2f, .72f, .52f),
        Colors.Transparent, Colors.Transparent, new Color("5c7e77") with { A = .7f }, new Color("c2d2d9"));

    private static readonly StringName GrassTint = "season_grass_tint", Snow = "season_snow";
    private Season? seasonShown;
    private Color seasonGround = SpringLook.Ground;
    private Node3D seasonFlowers = null!;

    private void SyncSeason() {
        var season = World.Season;
        if (seasonShown == season) return;
        seasonShown = season;
        var look = LookFor(season);
        bool winter = season == Season.Winter;
        terrainView.SetSeason(look.GrassTint, winter);
        dressingMaterial.SetShaderParameter(GrassTint, look.GrassTint);
        dressingMaterial.SetShaderParameter(Snow, winter);
        seasonFlowers.Visible = season == Season.Spring;
        seasonGround = look.Ground;
        foreach (var prop in props.Values) if (prop is TreeProp tree) ShowSeason(tree, season);
        foreach (var prop in leaving) if (prop is TreeProp tree) ShowSeason(tree, season);
    }

    private static SeasonLook LookFor(Season season) => season switch {
        Season.Summer => SummerLook,
        Season.Autumn => AutumnLook,
        Season.Winter => WinterLook,
        _ => SpringLook,
    };

    private static void ShowSeason(TreeProp tree, Season season) {
        if (tree.Canopy == null || tree.Leaves is not { } leaves || tree.LeafMaterial is not { } source) return;
        int species = WorldModels.TreeLook(tree.Id).Species;
        bool spruce = species == Tree3DShape.Spruce;
        tree.Canopy.Visible = season != Season.Winter || spruce;
        if (!tree.Canopy.Visible) return;
        var look = LookFor(season);
        var material = Tree3DShape.ForSeason(source, spruce ? look.Spruce : species == Tree3DShape.Birch ? look.Birch : look.Oak);
        if (tree.LeafShadow is { } shadow) shadow.MaterialOverride = material;
        for (int part = 0; part < tree.SwayParts.Length; part++) {
            if (tree.SwayParts[part].Mesh != leaves) continue;
            tree.SwayParts[part] = (leaves, material);
            break;
        }
        ModelKit.SetFade(leaves, material, tree.Falling != null ? TreeFallFade(tree) : tree.Fade);
    }
}
