using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    private bool ClickCave(InputEventMouseButton mouse, Vector2 at) {
        if (world.CaveLocation != null) {
            if (mouse.Pressed && !OverInterface && mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) {
                if (caveView.MapOpen) view.Zoom = PlayerControl.ZoomAfterWheel(view.Zoom, mouse.ButtonIndex);
                else caveView.Zoom = PlayerControl.ZoomAfterWheel(caveView.Zoom, mouse.ButtonIndex);
            }
            if (mouse is { Pressed: true, ButtonIndex: MouseButton.Left } && !OverInterface && !sheet.Visible && !findPrompt.Visible) {
                if (caveView.GraveAt(at) is Thing box) panel.Select(box);
                else caveView.ClickFind(at);
            }
            return true;
        }
        if (mouse is not { Pressed: true, ButtonIndex: MouseButton.Left } || OverInterface
            || view.Layer != Layer.Surface || !Diary.AvailableTo(world.Me, DiaryFind.Droppings)
            || !view.TryGroundPoint(at, out var ground) || ground.DistanceSquaredTo(ValleyCaves.Droppings) > .48f * .48f
            || world.Player.DistanceSquaredTo(ValleyCaves.Droppings) > 9)
            return false;
        world.UseCaveFind(World.CaveDroppings);
        RefreshLive();
        return true;
    }
}

public partial class WorldView {
    private Node3D? caveDroppings, cavePaper;

    internal void ShowCaveDroppings() {
        if (scene == null) return;
        if (caveDroppings == null) {
            caveDroppings = CaveFindModels.Build(CaveFindKind.Droppings);
            caveDroppings.Position = StandsAt(ValleyCaves.Droppings);
            cavePaper = CaveFindModels.Build(CaveFindKind.CrumpledPage);
            cavePaper.Position = new Vector3(.25f, .012f, .13f);
            caveDroppings.AddChild(cavePaper);
            scene.AddChild(caveDroppings);
        }
        caveDroppings.Visible = Layer == Layer.Surface && World.CaveLocation == null && World.Sees(ValleyCaves.Droppings);
        cavePaper!.Visible = Diary.AvailableTo(World.Me, DiaryFind.Droppings);
    }
}

internal sealed partial class CaveSystemView {
    private static readonly Vector3 BookOffset = new(.37f, .02f, .18f);
    private static readonly Vector3 PageOffset = new(.30f, .08f, -.19f);
    private static readonly Vector3 LootOffset = new(.30f, .01f, .14f);
    private Node3D? diary, page;
    private CampfireProp? campfire;
    private readonly Dictionary<int, Node3D> caveGraves = new();
    private readonly List<int> emptiedGraves = new();
    private readonly Node3D?[] lootModels = new Node3D?[ValleyCaves.DeadEnds.Length];

    internal void RefreshFinds() {
        if (world.CaveLocation == null) return;
        if (campfire == null) AddFinds();
        RefreshGraves();
        diary!.Visible = Diary.AvailableTo(world.Me, DiaryFind.Book);
        page!.Visible = Diary.AvailableTo(world.Me, DiaryFind.Ashes);
        campfire!.Fire.Visible = world.CaveFireLit;
        campfire.Light.LightEnergy = world.CaveFireLit ? 2.6f : 0;
        for (int i = 0; i < lootModels.Length; i++)
            if (lootModels[i] is Node3D prop) prop.Visible = !world.CaveLootTaken(i);
    }

    private void RefreshGraves() {
        emptiedGraves.Clear();
        foreach (var (id, _) in caveGraves)
            if (world.Find(id)?.CaveGrave == null) emptiedGraves.Add(id);
        foreach (int id in emptiedGraves) {
            caveGraves[id].GetParent().QueueFree();
            caveGraves.Remove(id);
        }
        foreach (var box in world.ThingsOf(ThingKind.Grave)) {
            if (box.CaveGrave is not { } at || caveGraves.ContainsKey(box.Id)) continue;
            var where = Layout.Position(at);
            var path = Layout.Passages[at.Passage];
            int node = at.Metres < Layout.Length(at.Passage) / 2 ? path.Start : path.End;
            var prop = WorldModels.Build(box).Root;
            prop.Position = where - Layout.Nodes[node];
            caveGraves.Add(box.Id, prop);
            AddProp(node, prop);
        }
    }

    internal Thing? GraveAt(Vector2 screen) {
        if (MapOpen) return null;
        foreach (var box in world.ThingsOf(ThingKind.Grave)) {
            if (box.CaveGrave is not { } at || !world.Reaches(box)) continue;
            if (CanPick(screen, Layout.Position(at) + Vector3.Up * .18f, .48f)) return box;
        }
        return null;
    }

    private void AddFinds() {
        var skeleton = WorldModels.BuildCaveRemains(CaveRemains.CurledSkeleton);
        skeleton.Position = new Vector3(-.34f, 0, .21f);
        AddProp(ValleyCaves.Diary, skeleton);
        diary = CaveFindModels.Build(CaveFindKind.Diary);
        diary.Position = BookOffset;
        AddProp(ValleyCaves.Diary, diary);
        campfire = CaveFindModels.Campfire();
        AddProp(ValleyCaves.Campfire, campfire.Root, campfire.Light);
        page = CaveFindModels.Build(CaveFindKind.BurnedPage);
        page.Position = PageOffset;
        AddProp(ValleyCaves.Campfire, page);
        for (int i = 0; i < lootModels.Length; i++) {
            int node = ValleyCaves.DeadEnds[i];
            var (remains, loot) = CaveFinds.DeadEnd(i);
            var bones = WorldModels.BuildCaveRemains(remains);
            bones.Position = new Vector3(-.27f, 0, .20f);
            AddProp(node, bones);
            if (loot is not { } kind) continue;
            var tool = CaveFindModels.Build(kind);
            tool.Position = LootOffset;
            AddProp(node, tool);
            lootModels[i] = tool;
        }
    }

    internal void ClickFind(Vector2 screen) {
        if (MapOpen) return;
        if (diary?.Visible == true && CanPick(screen, ValleyCaves.Diary, BookOffset, .40f)) {
            world.UseCaveFind(World.CaveDiary);
            return;
        }
        if ((page?.Visible == true || world.Me.DiaryFinds.Contains(DiaryFind.Ashes))
            && CanPick(screen, ValleyCaves.Campfire, PageOffset, .56f)) {
            world.UseCaveFind(World.CaveAshes);
            return;
        }
        for (int i = 0; i < lootModels.Length; i++) {
            if (lootModels[i]?.Visible == true && CanPick(screen, ValleyCaves.DeadEnds[i], LootOffset, .40f)) {
                world.UseCaveFind(i);
                return;
            }
        }
    }
}
