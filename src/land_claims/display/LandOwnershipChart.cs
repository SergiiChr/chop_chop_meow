using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the explored portions of the Valley and the Badlands in the same scale.</summary>
internal partial class LandOwnershipChart : Control {
    internal static readonly Color Fog = new("1f3441"), Owned = new("acd8ac"), StateProperty = new("edc583");
    private static readonly Color Water = new("639ca6"), Grass = new("6b8869"), Rock = new("a69b83"), Sand = new("c9ae82"), Grid = new("36515d");
    internal static readonly Color SurveyLine = new("ddc6fb");
    private static readonly Color SurveyFill = new(SurveyLine, .22f);
    private static readonly Color MarkerRim = new("172931");
    private static readonly Rect2I Tiles = BadlandsExploration.Tiles.Merge(new Rect2I(0, 0, Terrain.Size, Terrain.Size));
    private static readonly Vector2 MapOrigin = (Vector2)Tiles.Position - Vector2.One * .5f;
    private static readonly Vector2 MapSize = (Vector2)Tiles.Size;
    private const float PlayerZoom = 4, MaximumZoom = 12, DragDistanceSquared = 25;
    private readonly World world;
    private readonly Action claimChanged;
    private readonly List<Rect2> highlight = new();
    private byte[]? pixels;
    private ImageTexture? texture;
    private (int Valley, int Badlands)? explored;
    private int purchased;
    private Vector2? marker, press;
    private Vector2 center = MapOrigin + MapSize / 2, lastPointer;
    private float zoom = 1;
    private bool panning;
    private bool surveying;
    private Vector2? geologist;
    private SurveyZone? surveyZone;
    private SurveySite[] surveySites = [];
    internal event Action<Vector2>? SelectedForSurvey;

    internal bool Surveying {
        set {
            surveying = value;
            Inspect(GetHoveredClaim(), selectionChanged: true);
            QueueRedraw();
        }
    }

    internal void ShowSurvey(SurveyZone? zone, SurveySite[] sites) {
        surveyZone = zone; surveySites = sites; QueueRedraw();
    }

    internal LandOwnershipChart(World world, Action claimChanged) {
        this.world = world;
        this.claimChanged = claimChanged;
        Name = "land_ownership_chart";
        TextureFilter = TextureFilterEnum.Linear;
        MouseForcePassScrollEvents = false;
        Resized += QueueRedraw;
        MouseExited += () => Inspect(null);
        VisibilityChanged += () => {
            if (IsVisibleInTree()) return;
            Selection = null; press = null; panning = false;
            MouseDefaultCursorShape = CursorShape.Arrow;
            Inspect(null);
        };
        world.Replaced += () => explored = null;
    }

    internal (LandClaim Claim, Vector2 Point)? Selection { get; private set; }
    internal LandClaim? Inspected { get; private set; }

    private float PixelsPerMetre => Math.Min(Math.Max(0, Size.X - 32) / MapSize.X, Math.Max(0, Size.Y - 32) / MapSize.Y) * zoom;
    private Rect2 ViewportRect => new(Vector2.Zero, Size);

    /// <summary>The position of a surface point within this control.</summary>
    internal Vector2 Project(Vector2 worldPoint) => Size / 2 + (worldPoint - center) * PixelsPerMetre;

    private Vector2 Unproject(Vector2 point) => center + (point - Size / 2) / PixelsPerMetre;

    internal void ShowWholeMap() {
        zoom = 1;
        SetCenter(MapOrigin + MapSize / 2);
    }

    internal void CenterOnPlayer() {
        if (world.Caves.Underground) { ShowWholeMap(); return; }
        zoom = PlayerZoom;
        SetCenter(world.Player);
    }

    internal void ZoomBy(float amount) => ZoomAt(amount, Size / 2);

    private void ZoomAt(float amount, Vector2 localPoint) {
        if (PixelsPerMetre <= 0) return;
        float next = Math.Clamp(zoom * amount, 1, MaximumZoom);
        if (next == zoom) return;
        var anchor = Unproject(localPoint);
        zoom = next;
        SetCenter(anchor - (localPoint - Size / 2) / PixelsPerMetre);
    }

    private void SetCenter(Vector2 where) {
        center = where.Clamp(MapOrigin, MapOrigin + MapSize);
        Inspect(GetHoveredClaim());
        QueueRedraw();
    }

    internal void Refresh() {
        var revisions = (world.ExploredRevision, world.BadlandsExploredRevision);
        if (explored != revisions) {
            explored = revisions;
            BakeTerrain();
            Inspect(GetHoveredClaim());
            RebuildHighlight();
            QueueRedraw();
        }
        if (purchased != world.LandClaims.Purchased) {
            purchased = world.LandClaims.Purchased;
            QueueRedraw();
        }
        Vector2? player = world.Caves.Underground ? null : world.Player;
        if (marker != player) { marker = player; QueueRedraw(); }
        Vector2? lodging = world.GeologicalSurveys.Tent ?? world.GeologicalSurveys.Visit.Geologist?.Pos;
        if (geologist != lodging) { geologist = lodging; QueueRedraw(); }
    }

    private void BakeTerrain() {
        var data = pixels ??= new byte[Tiles.Size.X * Tiles.Size.Y * 4];
        for (int y = 0, at = 0; y < Tiles.Size.Y; y++)
            for (int x = 0; x < Tiles.Size.X; x++, at += 4) {
                var point = new Vector2(Tiles.Position.X + x, Tiles.Position.Y + y);
                var color = world.Explored(point) ? Ground(point) : Fog;
                data[at] = (byte)color.R8; data[at + 1] = (byte)color.G8; data[at + 2] = (byte)color.B8; data[at + 3] = 255;
            }
        using var image = Image.CreateFromData(Tiles.Size.X, Tiles.Size.Y, false, Image.Format.Rgba8, data);
        if (texture == null) texture = ImageTexture.CreateFromImage(image); else texture.Update(image);
    }

    private static Color Ground(Vector2 point) {
        if (BadlandsTerrain.Contains(point)) {
            if (BadlandsTerrain.InWater(point)) return Water;
            float height = BadlandsTerrain.Height(point);
            float high = Math.Clamp(height / 14, 0, 1);
            var ground = Grass.Lerp(Rock, high);
            // Fine contours stay on explored ground and follow the surveyed height.
            return height > 1 && Mathf.PosMod(height, 3) < .25f ? ground.Darkened(.16f) : ground;
        }
        if (SandIsland.Dry(point)) return Sand;
        if (Terrain.InLake(point) || Terrain.Sea(point)) return Water;
        if (Terrain.FromMountains(point) <= 0) return Rock;
        return Terrain.Beach(point) ? Sand : Grass;
    }

    public override void _GuiInput(InputEvent @event) {
        if (@event is InputEventMouseMotion motion) {
            if (press is Vector2 start && motion.Position.DistanceSquaredTo(start) > DragDistanceSquared) panning = true;
            if (panning && PixelsPerMetre > 0) {
                MouseDefaultCursorShape = CursorShape.Drag;
                SetCenter(center - (motion.Position - lastPointer) / PixelsPerMetre);
            } else if (!surveying) Inspect(ClaimAt(motion.Position)?.Claim);
            lastPointer = motion.Position;
            return;
        }
        if (@event is not InputEventMouseButton button) return;
        if (button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) {
            ZoomAt(button.ButtonIndex == MouseButton.WheelUp ? 1.25f : .8f, button.Position);
            AcceptEvent();
        } else if (button.ButtonIndex == MouseButton.Left) {
            if (button.Pressed) press = lastPointer = button.Position;
            else if (press != null) {
                var here = ClaimAt(button.Position);
                bool selected = !panning;
                press = null; panning = false;
                MouseDefaultCursorShape = CursorShape.Arrow;
                if (surveying) {
                    if (selected && here is { } tile) SelectedForSurvey?.Invoke(tile.Point);
                } else {
                    if (selected) Selection = here;
                    Inspect(here?.Claim, selected);
                }
            }
            AcceptEvent();
        }
    }

    private LandClaim? GetHoveredClaim() => panning || surveying ? null : ClaimAt(GetLocalMousePosition())?.Claim;

    private (LandClaim Claim, Vector2 Point)? ClaimAt(Vector2 localPoint) {
        if (PixelsPerMetre <= 0 || !ViewportRect.HasPoint(localPoint)) return null;
        var point = Unproject(localPoint);
        return world.Explored(point.Round()) && LandClaims.At(point) is LandClaim claim ? (claim, point) : null;
    }

    private void Inspect(LandClaim? claim, bool selectionChanged = false) {
        var next = claim ?? Selection?.Claim;
        if (Inspected == next) {
            if (selectionChanged) claimChanged();
            return;
        }
        Inspected = next;
        claimChanged();
        RebuildHighlight();
        QueueRedraw();
    }

    private void RebuildHighlight() {
        highlight.Clear();
        if (Inspected is not LandClaim claim) return;
        var bounds = claim.Bounds;
        int left = Mathf.FloorToInt(bounds.Position.X + .5f), right = Mathf.CeilToInt(bounds.End.X + .5f);
        int top = Mathf.FloorToInt(bounds.Position.Y + .5f), bottom = Mathf.CeilToInt(bounds.End.Y + .5f);
        // Join adjacent explored tiles into strips and clip them at the exact claim boundary.
        for (int y = top; y < bottom; y++) {
            int first = left;
            for (int x = left; x <= right; x++) {
                if (x < right && world.Explored(new Vector2(x, y))) continue;
                if (x > first) {
                    var strip = bounds.Intersection(new Rect2(first - .5f, y - .5f, x - first, 1));
                    if (strip.HasArea()) highlight.Add(strip);
                }
                first = x + 1;
            }
        }
    }

    public override void _Draw() {
        if (PixelsPerMetre <= 0) return;
        DrawRect(ViewportRect, Fog);
        if (texture != null) DrawTextureRect(texture, new Rect2(Project(MapOrigin), MapSize * PixelsPerMetre), false);
        if (!surveying && Inspected is LandClaim active) {
            var tint = new Color(world.LandClaims.Owns(active) ? Owned : StateProperty, .24f);
            foreach (var strip in highlight) DrawRect(new Rect2(Project(strip.Position), strip.Size * PixelsPerMetre), tint);
        }
        DrawGrid();
        if (surveying && surveyZone is SurveyZone selected) {
            var bounds = selected.Bounds;
            var rect = new Rect2(Project(bounds.Position), bounds.Size * PixelsPerMetre);
            DrawRect(rect, SurveyFill);
            DrawRect(rect, SurveyLine, false, 2);
        }
        foreach (var claim in LandClaims.All) {
            var color = world.LandClaims.Owns(claim) ? Owned : StateProperty;
            var bounds = claim.Bounds;
            var upperRight = new Vector2(bounds.End.X, bounds.Position.Y);
            var lowerLeft = new Vector2(bounds.Position.X, bounds.End.Y);
            float width = !surveying && Inspected == claim ? 3 : 1.5f;
            DrawEdge(bounds.Position, upperRight, color, width);
            DrawEdge(upperRight, bounds.End, color, width);
            DrawEdge(bounds.End, lowerLeft, color, width);
            DrawEdge(lowerLeft, bounds.Position, color, width);
            if (!surveying) continue;
            var middle = bounds.GetCenter();
            DrawEdge(new Vector2(middle.X, bounds.Position.Y), new Vector2(middle.X, bounds.End.Y), SurveyLine, 1);
            DrawEdge(new Vector2(bounds.Position.X, middle.Y), new Vector2(bounds.End.X, middle.Y), SurveyLine, 1);
        }
        if (marker is Vector2 player && ViewportRect.HasPoint(Project(player))) {
            var at = Project(player);
            DrawCircle(at, 10, MarkerRim, antialiased: true);
            DrawArc(at, 9, 0, Mathf.Tau, 24, Style.Rim, 1.5f, true);
            DrawCircle(at, 4, Style.Rim, antialiased: true);
        }
        if (surveying) {
            if (geologist is Vector2 lodging && world.Explored(lodging.Round()) && ViewportRect.HasPoint(Project(lodging))) {
                var at = Project(lodging);
                DrawCircle(at, 11, MarkerRim, antialiased: true);
                DrawCircle(at, 9, SurveyLine, antialiased: true);
                DrawString(Style.Head, at + new Vector2(-4, 5), "G", fontSize: 13, modulate: MarkerRim);
            }
            for (int i = 0; i < surveySites.Length; i++) {
                var at = Project(surveySites[i].Position);
                if (!ViewportRect.HasPoint(at)) continue;
                DrawCircle(at, 11, MarkerRim, antialiased: true);
                DrawCircle(at, 9, SurveyLine, antialiased: true);
                DrawString(Style.Head, at + new Vector2(-4, 5), (i + 1).ToString(), fontSize: 13, modulate: MarkerRim);
            }
        }
        DrawCompassAndScale();
    }

    private void DrawGrid() {
        float gap = (PixelsPerMetre >= 3 ? 20 : 50) * PixelsPerMetre;
        var origin = Project(Vector2.Zero);
        var color = new Color(Grid, .55f);
        for (float x = Mathf.PosMod(origin.X, gap); x < Size.X; x += gap)
            DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), color);
        for (float y = Mathf.PosMod(origin.Y, gap); y < Size.Y; y += gap)
            DrawLine(new Vector2(0, y), new Vector2(Size.X, y), color);
    }

    private void DrawCompassAndScale() {
        var at = new Vector2(39, 66);
        DrawCircle(at, 19, MarkerRim, antialiased: true);
        DrawArc(at, 19, 0, Mathf.Tau, 32, Grid.Lightened(.25f), 1, true);
        DrawLine(at + new Vector2(0, 10), at + new Vector2(0, -10), Style.Rim, 1.5f, true);
        DrawLine(at + new Vector2(-5, -4), at + new Vector2(0, -10), Style.Rim, 1.5f, true);
        DrawLine(at + new Vector2(5, -4), at + new Vector2(0, -10), Style.Rim, 1.5f, true);
        DrawString(Style.Head, new Vector2(33, 40), "N", fontSize: 18, modulate: Style.Rim);

        int metres = PixelsPerMetre >= 7 ? 10 : PixelsPerMetre >= 3 ? 25 : PixelsPerMetre >= 1.5f ? 50 : 100;
        var start = new Vector2(25, Size.Y - 26);
        var end = start + Vector2.Right * (metres * PixelsPerMetre);
        DrawLine(start, end, Style.Rim, 2);
        DrawLine(start - Vector2.Down * 6, start, Style.Rim, 2);
        DrawLine(end - Vector2.Down * 6, end, Style.Rim, 2);
        string label = metres switch { 10 => "10 m", 25 => "25 m", 50 => "50 m", _ => "100 m" };
        DrawString(Style.Bold, start + new Vector2(0, -11), label, fontSize: 15, modulate: Style.Rim);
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
