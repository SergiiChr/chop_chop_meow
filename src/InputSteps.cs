using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

/// <summary>Real input for the UI and network checks: keys, mouse and waiting for the game to react.</summary>
public partial class Game {
    /// <summary>Advances frame-bound input, layout or rendering; in UI checks each frame starts with the server's latest reply.</summary>
    private async Task Frames(int count = 2) {
        for (int i = 0; i < count; i++) { Settle(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    }

    private async Task Seconds(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Waits for a condition and fails with its description if it misses its deadline.</summary>
    private Task Until(Func<bool> done, string what, double seconds = 60, double pollingSeconds = 0, [CallerFilePath] string file = "") =>
        Until(done, static ready => ready, what, seconds, pollingSeconds, file);

    /// <summary>
    /// The least a network check waits for anything before it fails.
    /// Its line loses packets, and each loss of the same message doubles the wait for the next try, so an order can take several seconds to land.
    /// </summary>
    private const double NetWaitSeconds = 10;

    /// <summary>Reads once per poll and returns the first value that meets the expectation. By default it polls every frame.</summary>
    private async Task<T> Until<T>(Func<T> read, Func<T, bool> done, string what, double seconds = 60, double pollingSeconds = 0, [CallerFilePath] string file = "") {
        WaitingFor(what);
        if (Launch.Has("--net-check")) seconds = Math.Max(seconds, NetWaitSeconds);
        try {
            var (met, value) = await TryUntil(read, done, seconds, pollingSeconds);
            Require(met, $"{what} never happened within {seconds:g} s.", file);
            return value;
        } finally { WaitingFor(""); }
    }

    /// <summary>Reports whether the expectation was met when reaching the deadline is a valid outcome.</summary>
    private async Task<(bool Met, T Value)> TryUntil<T>(Func<T> read, Func<T, bool> done, double seconds, double pollingSeconds = 0) {
        ulong deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        ulong interval = (ulong)Math.Ceiling(pollingSeconds * 1000);
        T value = read();
        while (!done(value)) {
            ulong now = Time.GetTicksMsec();
            if (now >= deadline) return (false, value);
            ulong next = Math.Min(now + interval, deadline);
            Settle(deadline);
            if (Time.GetTicksMsec() >= deadline) return (false, value);
            do {
                await NextFrame();
                now = Time.GetTicksMsec();
            } while (now < next);
            if (now > deadline) return (false, value);
            value = read();
        }
        return (true, value);
    }

    private async Task KeyStroke(Key key) {
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true });
        await Frames();
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = false });
        await Frames();
    }

    /// <summary>
    /// Whether a control can still take the pointer.
    /// A page that rebuilds on a refresh frees its old controls, so one found a frame ago may be gone or about to go.
    /// </summary>
    private static bool Live([NotNullWhen(true)] Control? control) => control != null && IsInstanceValid(control) && !control.IsQueuedForDeletion() && control.IsVisibleInTree();

    /// <summary>Window position of a control's centre, scrolled into view first.</summary>
    private async Task<Vector2> At(Control control) {
        Require(control.IsVisibleInTree(), $"{control.Name} must be on screen for the pointer to reach it.");
        string name = control.Name;
        await ScrollIntoView(control);
        Require(Live(control), $"{name} was freed while scrolling to it: click a page's control by its name so it is looked up again.");
        return Reachable(control);
    }

    private async Task ScrollIntoView(Control control) {
        for (Node? n = control.GetParent(); n != null; n = n.GetParent()) if (n is ScrollContainer scroll) scroll.EnsureControlVisible(control);
        await Frames();
    }

    /// <summary>
    /// Finds a control of the open page by name, scrolled into view, looking it up again when a page refresh freed it on the way.
    /// Controls are found here rather than held across frames because a page rebuilds itself when what it shows changes.
    /// </summary>
    private async Task<(Control Control, Vector2 At)> At(string name) {
        for (int tries = 1; ; tries++) {
            var control = (await Until(() => OnPage(name), Live, $"{name} showing on the open page", 3))!;
            await ScrollIntoView(control);
            if (Live(control)) return (control, Reachable(control));
            Require(tries < 5, $"{name} kept being rebuilt before the pointer reached it.");
        }
    }

    /// <summary>Window position of a control's centre once it is scrolled into view.</summary>
    private Vector2 Reachable(Control control) {
        // A control cut off by a parent that clips, such as a folded Tools window, takes no pointer there.
        var centre = control.GetGlobalRect().GetCenter();
        for (Node? n = control.GetParent(); n != null; n = n.GetParent())
            Require(n is not Control { ClipContents: true } clip || clip.GetGlobalRect().HasPoint(centre), $"{control.Name} must not be cut off by {n.Name} for the pointer to reach it.");
        return WindowPoint(control);
    }

    /// <summary>Window position of a spot just inside a control's lower edge, scrolled into view first.</summary>
    private async Task<Vector2> AtFoot(Control control) {
        await At(control);
        return WindowPoint(control, new Vector2(control.Size.X / 2, control.Size.Y - 2));
    }

    /// <summary>Where a control's centre is in the window, through its canvas layer and the window's stretch.</summary>
    public static Vector2 WindowPoint(Control control) => WindowPoint(control, control.Size / 2);

    /// <summary>Where a point given in a control's own units is in the window.</summary>
    private static Vector2 WindowPoint(Control control, Vector2 local) => control.GetViewport().GetFinalTransform() * (control.GetGlobalTransformWithCanvas() * local);

    /// <summary>Moves the mouse onto a control.</summary>
    private async Task Hover(Control control) {
        var at = await At(control);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Frames();
    }

    /// <summary>Moves the mouse onto a point of the world on screen.</summary>
    private async Task Hover(Vector2 point) {
        var at = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        await Frames();
    }

    /// <summary>Turns the first-person view toward a direction on the ground with one sideways mouse move.</summary>
    private void LookAlong(Vector2 heading) {
        var window = GetViewport().GetFinalTransform();
        var center = window * GetViewport().GetVisibleRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion {
            Position = center,
            GlobalPosition = center,
            Relative = window.BasisXform(new Vector2(view.FirstPersonForward.AngleTo(heading) / .0025f, 0))
        });
    }

    /// <summary>Moves the mouse by so many pixels with its pointer held at the middle of the window, as mouse look does: right and down are positive.</summary>
    private async Task LookBy(Vector2 pixels) {
        var window = GetViewport().GetFinalTransform();
        var center = window * GetViewport().GetVisibleRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Position = center, GlobalPosition = center, Relative = window.BasisXform(pixels) });
        await Frames();
    }

    /// <summary>Opens an option button with a click and picks an item with the arrow keys and Enter.</summary>
    private async Task Choose(OptionButton picker, int index) {
        await Click(picker);
        // The popup opens with nothing focused, so the first press lands on the first item.
        for (int i = 0; i <= index; i++) await KeyStroke(Key.Down);
        await KeyStroke(Key.Enter);
    }

    // Where in the window the last click pressed and when the game had handled that press, so the next click there waits long enough not to make a double click.
    private Vector2? lastClicked;
    private ulong lastClickAt;

    /// <summary>Clicks a control of the open page by name: the standard way to click one, since a held control may have been rebuilt.</summary>
    private async Task Click(string name, bool alt = false) {
        var (control, at) = await At(name);
        await Press(control, at, alt);
    }

    private async Task Click(Control control, bool alt = false) => await Press(control, await At(control), alt);

    private async Task Press(Control control, Vector2 at, bool alt) {
        await Apart(at, control);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, AltPressed = alt, ButtonMask = MouseButtonMask.Left, Position = at, GlobalPosition = at, Pressed = true });
        await Frames();
        Handled(at);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, AltPressed = alt, Position = at, GlobalPosition = at, Pressed = false });
        await Frames();
    }

    /// <summary>Waits until a press at a window point is a click of its own, not the second half of a double click with the press before it there.</summary>
    private async Task Apart(Vector2 at, Control control) {
        ulong interval = (control as ItemSlot)?.Controls?.IntervalMs ?? SlotInput.DoubleClickMs;
        if (lastClicked == at) while (Time.GetTicksMsec() - lastClickAt <= interval) await NextFrame();
    }

    /// <summary>Notes a press at a window point once the frames after it have passed, by which time the game has handled it: parsed input waits for the next frame.</summary>
    private void Handled(Vector2 at) { lastClicked = at; lastClickAt = Time.GetTicksMsec(); }

    /// <summary>Clicks a point on screen. A press <paramref name="atOnce"/> lands in this frame, before a worker can walk in front of a spot just picked.</summary>
    private async Task Click(Vector2 point, bool atOnce = false) {
        var at = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Position = at, GlobalPosition = at, Pressed = true });
        if (atOnce) Input.FlushBufferedEvents();
        await Frames();
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at, Pressed = false });
        await Frames();
    }

    /// <summary>
    /// Two clicks within a double click's time, the second press also flagged as a double click the way Godot reports one.
    /// Each press and release waits out the frames after it, as real ones do, so a page the first click redraws is drawn before the second press.
    /// </summary>
    private async Task DoubleClick(Control control, double gap = 0) => await DoublePress(control, await At(control), gap);

    /// <summary>Double clicks a control of the open page by name, looking it up again if a page refresh freed it.</summary>
    private async Task DoubleClick(string name, double gap = 0) {
        var (control, at) = await At(name);
        await DoublePress(control, at, gap);
    }

    private async Task DoublePress(Control control, Vector2 at, double gap) {
        await Apart(at, control);
        await DoublePress(at, gap);
        Handled(at);
    }

    /// <summary>Double clicks a window point in the world, as <see cref="DoubleClick(Control)"/> does a control.</summary>
    private async Task DoubleClick(Vector2 point, bool atOnce = false) => await DoublePress(GetViewport().GetFinalTransform() * point, atOnce: atOnce);

    /// <summary>
    /// Two presses and releases at a window point, the second press flagged as a double click.
    /// Like a player's quick presses, each comes on the frame after the last without waiting for the server, so slow frames cannot push the
    /// second press past the double click's time; the frames after the last release wait for it.
    /// </summary>
    private async Task DoublePress(Vector2 at, double gap = 0, bool atOnce = false) {
        foreach (bool second in new[] { false, true }) {
            if (second && gap > 0) await Task.Delay(TimeSpan.FromSeconds(gap));
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Position = at, GlobalPosition = at, Pressed = true, DoubleClick = second });
            if (atOnce) Input.FlushBufferedEvents();
            await NextFrame();
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = at, GlobalPosition = at, Pressed = false });
            await NextFrame();
        }
        // The last release is delivered on a frame; settle its commands before the caller reads the result.
        await Frames();
    }

    /// <summary>Waits for the next frame, which takes the input sent before it, without waiting for the server.</summary>
    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Picks up a cell's stack with a left click, which on a cell with a use waits out a possible second press first.</summary>
    private async Task PickUp(Control cell) {
        await Click(cell);
        await Until(() => !cursor.Empty, "the stack going onto the cursor", 3);
    }

    /// <summary>Picks up half a cell's stack with a right click.</summary>
    private async Task PickUpHalf(Control cell) {
        await RightClick(cell);
        await Until(() => !cursor.Empty, "half the stack going onto the cursor", 3);
    }

    /// <summary>Presses the left button on one control and lets it go over another.</summary>
    private async Task PressAndLetGoOver(Control from, Control to) {
        var start = await At(from); var end = await At(to);
        await Apart(start, from);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Position = start, GlobalPosition = start, Pressed = true });
        await Frames();
        Handled(start);
        Input.ParseInputEvent(new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = end, GlobalPosition = end, Relative = end - start });
        await Frames(1);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = end, GlobalPosition = end, Pressed = false });
        await Frames();
    }

    /// <summary>Picks up a cell's stack and puts it down on another cell with a second left click.</summary>
    private async Task Carry(Control from, Control to) {
        await PickUp(from);
        await Click(to);
    }

    /// <summary>Presses the left button at one window point and moves in steps to another, keeping it held; returns where it ends.</summary>
    private async Task<Vector2> HoldOver(Vector2 start, Vector2 end) {
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Position = start, GlobalPosition = start, Pressed = true });
        await Frames();
        for (int i = 1; i <= 8; i++) {
            var at = start.Lerp(end, i / 8f);
            Input.ParseInputEvent(new InputEventMouseMotion { ButtonMask = MouseButtonMask.Left, Position = at, GlobalPosition = at, Relative = (end - start) / 8 });
            await Frames(1);
        }
        return end;
    }

    /// <summary>Lets go of the left button at a window point.</summary>
    private async Task LetGo(Vector2 end) {
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = end, GlobalPosition = end, Pressed = false });
        await Frames();
    }

    /// <summary>Drags a window by a spot just inside its top left corner, clear of what it holds, by a distance in the interface's units.</summary>
    private async Task MoveWindow(Control window, Vector2 by) {
        var corner = new Vector2(6, 6);
        await LetGo(await HoldOver(WindowPoint(window, corner), WindowPoint(window, corner + by)));
    }

    /// <summary>Picks up half a cell's stack with a right click and puts it down on another cell with a left click.</summary>
    private async Task SplitTo(Control from, Control to) {
        await PickUpHalf(from);
        await Click(to);
    }

    /// <summary>Clicks open ground beside the player with the given mouse button.</summary>
    private async Task ClickGround(MouseButton button = MouseButton.Left) {
        await Frames();
        var open = Enumerable.Range(1, 6).SelectMany(r => Enumerable.Range(0, 8).Select(a => world.Player + Vector2.Right.Rotated(a * Mathf.Tau / 8) * r))
            .First(at => {
                var screen = view.Screen(at);
                return GetViewport().GetVisibleRect().HasPoint(screen) && Uncovered(screen) && view.Pick(screen) == null && view.PickWorker(screen) == null;
            });
        if (button == MouseButton.Right) await RightClick(open, 0); else await Click(view.Screen(open));
    }

    /// <summary>Clicks a thing in the world where its model shows, clear of workers and of the panels over the world.</summary>
    private async Task ClickOn(Thing thing) => await Click(await SpotOn(thing), atOnce: true);

    /// <summary>Double clicks a thing in the world where its model shows, clear of workers and of the panels over the world.</summary>
    private async Task DoubleClickOn(Thing thing) => await DoubleClick(await SpotOn(thing), atOnce: true);

    /// <summary>A point on a thing's model in the world that a click reaches, clear of workers and of the panels over it.</summary>
    private async Task<Vector2> SpotOn(Thing thing) {
        // Sample after the view has processed any camera, panel or fixture changes before the click.
        await Frames();
        Vector2? Spot() {
            for (int i = 0; i < 24; i++) {
                var point = view.Screen(thing.Pos, i * .15f);
                if (view.Pick(point)?.Id == thing.Id && view.PickWorker(point) == null && Uncovered(point)) return point;
            }
            return null;
        }
        return (await Until(Spot, spot => spot.HasValue, $"a visible spot on the {thing.Kind} clear of panels and workers", 3))!.Value;
    }

    /// <summary>Whether a click at this point reaches the world rather than a panel over it.</summary>
    private bool Uncovered(Vector2 point) => ui.GetChildren().OfType<Control>().All(c => !c.Visible || c.MouseFilter == Control.MouseFilterEnum.Ignore || !(layer.Transform * c.GetGlobalRect()).HasPoint(point));

    /// <summary>Esc until no placement, side panel or backpack drawer is left; with nothing open it does nothing, so it never opens the pause menu.</summary>
    private async Task CloseWithEsc() {
        // A page about something a check has just removed closes by itself on the panel's next refresh after the window hears of it,
        // and Esc pressed after that would open the pause menu.
        await Frames(1);
        await Until(() => !panel.SubjectGone, "the page of something that is gone closing", 3);
        for (int i = 0; i < 3 && (player.Mode.Placing != null && player.CanCancelMode || panel.Visible || bag.Visible); i++) await KeyStroke(Key.Escape);
    }

    /// <summary>Whole spots round the player, two to four tiles out and the nearest ring first: where a check puts something the player can reach.</summary>
    private IEnumerable<Vector2> SpotsNearby() =>
        Enumerable.Range(2, 3).SelectMany(r => Enumerable.Range(0, 8).Select(a => (world.Player + Vector2.Right.Rotated(a * Mathf.Tau / 8) * r).Round()));

    /// <summary>
    /// The first of <see cref="SpotsNearby"/> the player can stand on whose point <paramref name="height"/> above the ground shows clear of the panels and of anything a click would pick:
    /// where a check puts something to click.
    /// </summary>
    private Vector2 ClearSpotNearby(float height = .5f) {
        var spots = SpotsNearby().Where(p => world.CanStand(p) && Uncovered(view.Screen(p, height)) && view.Pick(view.Screen(p, height)) == null).Take(1).ToArray();
        Require(spots.Length > 0, $"No spot near the player at {world.Player} is free, on screen and clear of the panels.");
        return spots[0];
    }

    /// <summary>Holds D until the player moves, so it shows the world is not held.</summary>
    private async Task<bool> PlayerWalks() {
        var from = world.Player;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = true });
        await TryUntil(() => world.Player, at => at != from, 1);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Keycode = Key.D, Pressed = false });
        await Frames();
        return world.Player != from;
    }

    private async Task Wheel(Vector2 point, MouseButton wheel = MouseButton.WheelDown) {
        var at = GetViewport().GetFinalTransform() * point;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = wheel, Position = at, GlobalPosition = at, Pressed = true, Factor = 1 });
        await Frames();
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = wheel, Position = at, GlobalPosition = at, Pressed = false, Factor = 1 });
        await Frames();
    }

    private async Task Type(string text) {
        foreach (char c in text) {
            Input.ParseInputEvent(new InputEventKey { Keycode = (Key)c, Unicode = c, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { Keycode = (Key)c, Unicode = c, Pressed = false });
            await Frames(1);
        }
    }

    /// <summary>Right clicks a control of the open page by name, looking it up again if a page refresh freed it.</summary>
    private async Task RightClick(string name) => await RightClickAt((await At(name)).At);

    private async Task RightClick(Control control) => await RightClickAt(await At(control));

    private async Task RightClickAt(Vector2 at) {
        // A right press comes between two left ones, so a left click after it makes no double click either.
        lastClicked = null;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = at, GlobalPosition = at, Pressed = true });
        await Frames();
        RightRelease(at);
        await Frames();
    }

    /// <summary>
    /// Runs a step with a key held down, and lets go of it even when the step fails. The game has read the release by the
    /// time it returns, so whatever the check does next is not met by one more step from a key it let go of.
    /// </summary>
    private async Task Holding(Key key, Func<Task> step) {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        try { await step(); } finally { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }); }
        await Frames(1);
    }

    private async Task RightClick(Vector2 at, float height = .2f) {
        var point = RightPress(at, height);
        await Frames();
        RightRelease(point);
        await Frames();
    }

    /// <summary>Presses the right mouse button on a world position, and returns the screen point for the release.</summary>
    private Vector2 RightPress(Vector2 at, float height = .2f) {
        var point = GetViewport().GetFinalTransform() * view.Screen(at, height);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, ButtonMask = MouseButtonMask.Right, Position = point, GlobalPosition = point, Pressed = true });
        return point;
    }

    private static void RightRelease(Vector2 point) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Right, Position = point, GlobalPosition = point, Pressed = false });

    /// <summary>Lets go of right mouse and waits for gathering to stop in the window and on its server when it hosts one.</summary>
    private async Task ReleaseGather(Vector2 press) {
        RightRelease(press);
        await Until(() => !Input.IsMouseButtonPressed(MouseButton.Right) && !view.Gathering && world.Me.GatherTarget == 0
            && (hosted == null || HostedMe.GatherTarget == 0), "the right mouse release stopping gathering", 2);
    }
}
