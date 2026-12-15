using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the explored portions of the Valley and the Badlands in the same scale.</summary>
internal partial class LandOwnershipChart : Control {
    private static readonly Color Fog = new("1e2d35"), Water = new("507e8c"), Grass = new("77835b"), Rock = new("8c8173"), Sand = new("bea986");
    private static readonly Color Owned = new("a8d8aa"), StateProperty = new("e5bc79");
    private static readonly Rect2I Tiles = BadlandsExploration.Tiles.Merge(new Rect2I(0, 0, Terrain.Size, Terrain.Size));
    private static readonly Vector2 MapOrigin = (Vector2)Tiles.Position - Vector2.One * .5f;
    private readonly World world;
    private readonly Action claimChanged;
    private readonly byte[] pixels = new byte[Tiles.Size.X * Tiles.Size.Y * 4];
    private ImageTexture? texture;
    private (int Valley, int Badlands)? explored;
    private int purchased;
    private LandClaim? pointed;
    private bool overChart;
    private Vector2? marker;

    internal LandOwnershipChart(World world, Action claimChanged) {
        this.world = world;
        this.claimChanged = claimChanged;
        Name = "land_ownership_chart";
        TextureFilter = TextureFilterEnum.Nearest;
        Resized += QueueRedraw;
        MouseExited += () => PointTo(null, false);
        world.Replaced += () => explored = null;
    }

    internal (LandClaim Claim, Vector2 Point)? Selection { get; private set; }
    internal LandClaim? ShownClaim => overChart ? pointed : Selection?.Claim;

    internal void ClearSelection() {
        Selection = null;
        PointTo(null, false);
    }

    internal void Fit(Vector2 room) {
        float wanted = Math.Max(0, Math.Min(room.X, room.Y * Tiles.Size.X / Tiles.Size.Y));
        if (!Mathf.IsEqualApprox(wanted, CustomMinimumSize.X)) CustomMinimumSize = new Vector2(wanted, 0);
    }

    private Rect2 Frame {
        get {
            float scale = Math.Min(Size.X / Tiles.Size.X, Size.Y / Tiles.Size.Y);
            var size = (Vector2)Tiles.Size * scale;
            return new Rect2((Size - size) / 2, size);
        }
    }

    /// <summary>The position of a surface point within this control.</summary>
    internal Vector2 Project(Vector2 worldPoint) => Frame.Position + (worldPoint - MapOrigin) * (Frame.Size.X / Tiles.Size.X);

    internal void Refresh() {
        var revisions = (world.ExploredRevision, world.BadlandsExploredRevision);
        if (explored != revisions) {
            explored = revisions;
            BakeTerrain();
            var mouse = GetLocalMousePosition();
            PointTo(ClaimAt(mouse)?.Claim, new Rect2(Vector2.Zero, Size).HasPoint(mouse));
            QueueRedraw();
        }
        if (purchased != world.LandClaims.Purchased) {
            purchased = world.LandClaims.Purchased;
            QueueRedraw();
        }
        Vector2? player = world.Caves.Underground ? null : world.Player;
        if (marker != player) { marker = player; QueueRedraw(); }
    }

    private void BakeTerrain() {
        for (int y = 0, at = 0; y < Tiles.Size.Y; y++)
            for (int x = 0; x < Tiles.Size.X; x++, at += 4) {
                var point = new Vector2(Tiles.Position.X + x, Tiles.Position.Y + y);
                var color = world.Explored(point) ? Ground(point) : Fog;
                pixels[at] = (byte)color.R8; pixels[at + 1] = (byte)color.G8; pixels[at + 2] = (byte)color.B8; pixels[at + 3] = 255;
            }
        using var image = Image.CreateFromData(Tiles.Size.X, Tiles.Size.Y, false, Image.Format.Rgba8, pixels);
        if (texture == null) texture = ImageTexture.CreateFromImage(image); else texture.Update(image);
    }

    private static Color Ground(Vector2 point) {
        if (BadlandsTerrain.Contains(point)) {
            if (BadlandsTerrain.InWater(point)) return Water;
            float high = Math.Clamp(BadlandsTerrain.Height(point) / 16, 0, 1);
            return Grass.Lerp(Rock, high);
        }
        if (SandIsland.Dry(point)) return Sand;
        if (Terrain.InLake(point) || Terrain.Sea(point)) return Water;
        if (Terrain.FromMountains(point) <= 0) return Rock;
        return Terrain.Beach(point) ? Sand : Grass;
    }

    public override void _GuiInput(InputEvent @event) {
        if (@event is InputEventMouseMotion motion) PointTo(ClaimAt(motion.Position)?.Claim, true);
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
        Selection = ClaimAt(press.Position);
        PointTo(Selection?.Claim, true);
        claimChanged();
        AcceptEvent();
    }

    private (LandClaim Claim, Vector2 Point)? ClaimAt(Vector2 localPoint) {
        var frame = Frame;
        if (!frame.HasPoint(localPoint)) return null;
        var point = MapOrigin + (localPoint - frame.Position) * (Tiles.Size.X / frame.Size.X);
        return world.Explored(point.Round()) && LandClaims.At(point) is LandClaim claim ? (claim, point) : null;
    }

    private void PointTo(LandClaim? claim, bool over) {
        if (pointed == claim && overChart == over) return;
        pointed = claim;
        overChart = over;
        claimChanged();
        QueueRedraw();
    }

    public override void _Draw() {
        if (texture == null || Frame.Size.X <= 0) return;
        DrawTextureRect(texture, Frame, false);
        foreach (var claim in LandClaims.All) {
            var color = world.LandClaims.Owns(claim) ? Owned : StateProperty;
            var bounds = claim.Bounds;
            var upperRight = new Vector2(bounds.End.X, bounds.Position.Y);
            var lowerLeft = new Vector2(bounds.Position.X, bounds.End.Y);
            float width = ShownClaim == claim ? 3 : 1.5f;
            DrawEdge(bounds.Position, upperRight, color, width);
            DrawEdge(upperRight, bounds.End, color, width);
            DrawEdge(bounds.End, lowerLeft, color, width);
            DrawEdge(lowerLeft, bounds.Position, color, width);
        }
        if (marker is Vector2 player && Frame.HasPoint(Project(player))) {
            var center = Project(player);
            DrawCircle(center, 6, Fog, antialiased: true);
            DrawCircle(center, 4, Style.Rim, antialiased: true);
        }
    }

    private void DrawEdge(Vector2 from, Vector2 to, Color color, float width) {
        var along = (to - from).Normalized();
        var inside = new Vector2(-along.Y, along.X) * .5f;
        int segments = Mathf.CeilToInt(from.DistanceTo(to));
        Vector2? start = null;
        for (int i = 0; i < segments; i++) {
            var at = from.Lerp(to, (i + .5f) / segments);
            if (world.Explored((at + inside).Round())) {
                start ??= from.Lerp(to, (float)i / segments);
            } else if (start is Vector2 first) {
                DrawLine(Project(first), Project(from.Lerp(to, (float)i / segments)), color, width, true);
                start = null;
            }
        }
        if (start is Vector2 last) DrawLine(Project(last), Project(to), color, width, true);
    }
}
