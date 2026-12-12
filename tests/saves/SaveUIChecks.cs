using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunSaveUIChecks(Thing chest) => Test(() => CheckQuickSaveAndLoadRestorePlayerAndChest(chest));

    /// <summary>F5 saves into a slot, F9 and the pause menu load it, restoring position, stored items and the hotbar.</summary>
    private async Task CheckQuickSaveAndLoadRestorePlayerAndChest(Thing chest) {
        await KeyStroke(Key.C);
        Require(ShownPage() == "Crafting", "The crafting panel must be open before quick save.");
        var savedPosition = world.Player;
        var savedSlots = Enumerable.Range(0, 9).Select(world.HotbarItem).ToArray(); int savedActiveSlot = world.ActiveHotbar;
        await KeyStroke(Key.F5);
        Require(startMenu.Visible, "F5 in a new game must open the save slots.");
        Require(FindButton(startMenu.Screen, "Slot 1 · empty") != null,
            "F5 in a new game must offer the empty first slot.");
        Require(FindButton(startMenu.Screen, "Autosave · empty") == null,
            "F5 in a new game must leave out the autosave.");
        await Click(FindButton(startMenu.Screen, "Slot 1 · empty")!);
        Require(Saves.SlotUsed(1), "Choosing a slot must write the save.");
        Require(!startMenu.Visible, "Choosing a slot must close the slot list.");
        Require(!view.Paused, "Choosing a slot must resume the game.");
        int savedWood = chest.Inventory["wood"];
        Require(savedWood > 0 && Hosted.Find(chest.Id)!.Inventory.Remove("wood", 1) == 1, "The chest must hold wood to take out after saving.");
        await Holding(Key.D, () => Until(() => world.Player.DistanceTo(savedPosition) > .1f && view.Footpaths.WornGround > 0,
            "the player moving and wearing the ground after saving", 2));
        await KeyStroke(Key.F9);
        // Half a second of play passes before the first footfall wears the loaded world's ground.
        Require(view.Footpaths.WornGround == 0, "A loaded game must start on unworn ground, not on the footpaths of the game before.");
        // Two footfalls' time spent standing still.
        await Seconds(1.2);
        Require(view.Footpaths.WornAt(world.Player) == 0, "Standing still must not wear the ground underfoot.");
        Require(world.Player.DistanceTo(savedPosition) < .01f && world.Things.Any(t => t.Id == chest.Id && t.Inventory["wood"] == savedWood), "F9 must restore position and stored items from disk.");
        Require(Enumerable.Range(0, 9).Select(world.HotbarItem).SequenceEqual(savedSlots) && world.ActiveHotbar == savedActiveSlot, "F5 and F9 must preserve hotbar references and selection.");
        Warp(Hosted, world.Player + Vector2.One); await CloseWithEsc();
        await KeyStroke(Key.Escape);
        await Click(FindButton(menu, "Load")!);
        Require(FindButton(startMenu.Screen, "Slot 2 · empty")!.Disabled, "The load screen must disable empty slots.");
        await Click(startMenu.Screen.GetChildren().OfType<Button>().First(b => b.Text.StartsWith("Slot 1 · ")));
        Require(!startMenu.Visible, "Loading from the pause menu must close the start menu.");
        Require(!menu.Visible, "Loading from the pause menu must close the pause menu.");
        Require(!view.Paused, "Loading from the pause menu must resume the world.");
        Require(world.Player.DistanceTo(savedPosition) < .01f, "Loading from the pause menu must restore the saved position.");
    }

    /// <summary>A window joins before it has the world, which must not read as everything it remembers being gone.</summary>
    private async Task CheckLoadRemembersWhatIsOutOfSight() {
        await CloseWithEsc();
        var home = world.Player;
        var tree = world.Things.Where(t => t.Kind == ThingKind.Tree).MinBy(t => t.Pos.DistanceTo(Terrain.Spawn))!;
        var cliff = Cliff.Of(ThingKind.Iron);
        await WarpAndWait(Terrain.Spawn);
        await Until(() => world.Remembered(tree.Id) != null, "the window remembering the tree near the clearing", 3);
        await WarpAndWait(cliff.MineSpot + cliff.Face * 3);
        Require(world.Remembered(tree.Id) != null && !world.Sees(tree.Pos), "The player must remember a tree they have walked away from.");
        await KeyStroke(Key.Escape); await Click(menu.SaveButton); await Click(FindButton(startMenu.Screen, Saves.SlotLabel(2))!);
        await Until(() => Saves.SlotUsed(2), "the server writing the save");
        await KeyStroke(Key.Escape); await KeyStroke(Key.F9); await StartedGame();
        Require(world.Remembered(tree.Id) != null, "A load must keep what the player remembers around the clearing, where a window stands until the world arrives.");
        await WarpAndWait(home); await CloseWithEsc();
    }

    private async Task CheckLoadEndsClickModeAndSelection() {
        var chest = world.Things.First(t => t.Kind == ThingKind.Chest);
        await CloseWithEsc(); await ClickOn(chest);
        Require(Shows(chest), "A click must select the chest.");
        await KeyStroke(Key.Key3);
        Require(player.Mode.Placing == ThingKind.Chest && view.Selection.Thing == chest.Id, "A plan's hotkey must enter placement and keep the selection.");
        await KeyStroke(Key.F9); await StartedGame();
        // The view copies the selection from the game on its next process frame.
        await Frames();
        Require(player.Mode is ClickMode.Normal, "A load must end placement.");
        Require(view.Selection == default, "A load must clear the selection.");
        await CloseWithEsc();
    }

    /// <summary>A load ends a crate lift under way, since finishing it on the crate from before the load would copy the crate into the backpack.</summary>
    private async Task CheckLoadEndsCrateLiftUnderWay() {
        await CloseWithEsc();
        var crate = Hosted.Add(ThingKind.Crate, world.Player + new Vector2(1, 0));
        int carried = world.Backpack["crate"];
        string saved = "";
        void HearSave(string message) { if (message.StartsWith("Settlement saved") || message.StartsWith("Save failed")) saved = message; }
        net.Said += HearSave;
        try {
            await KeyStroke(Key.F5);
            await Until(() => saved != "", "the server answering the quick save", 3);
            Require(saved.StartsWith("Settlement saved"), saved);
        } finally { net.Said -= HearSave; }
        var point = view.Screen(crate.Pos, .3f);
        Require(view.Pick(point)?.Id == crate.Id, "The crate fixture must be selectable.");
        var windowPoint = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = windowPoint, GlobalPosition = windowPoint, Pressed = true });
        await Until(() => view.Lifting == crate.Id && view.LiftProgress > 0, "the player's crate lift getting under way", 3);
        await KeyStroke(Key.F9);
        await StartedGame();
        await Until(() => view.Lifting == 0, "the load clearing the crate lift before the button is released", 3);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = windowPoint, GlobalPosition = windowPoint, Pressed = false });
        await Until(() => !Input.IsMouseButtonPressed(MouseButton.Right), "the right mouse release reaching the game", 3);
        Settle();
        Require(world.Backpack["crate"] == carried && world.Find(crate.Id) != null, "Loading while a crate is held under the right button must leave it on the ground, and not in the backpack too.");
        RemoveThings(Hosted, t => t.Id == crate.Id);
        await CloseWithEsc();
    }
}
