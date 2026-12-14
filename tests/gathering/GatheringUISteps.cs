using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Cuts the fallen trunk of a small tree and waits for its single grounded Log.</summary>
    private async Task<Thing> CutSmallFallenTrunk(int tree) {
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single(t => t.OfTree == tree);
        await Until(() => view.PropOf(trunk.Id) is FallenTrunkProp { Shown: true, Body.Visible: true },
            "the fallen trunk lying on the ground where the tree landed", 5);
        var held = RightPress(trunk.Pos, .23f);
        await Until(() => view.PlayerAnimation == ActorAction.CutGroundedWood, "the player reaching the side of the trunk and swinging the axe", 6);
        var across = Vector2.FromAngle(trunk.Rotation).Orthogonal();
        Require(Mathf.Abs((world.Player - trunk.Pos).Dot(across)) > .55f, "the player should work from beside the trunk, clear of the bark");
        await Until(() => world.Find(trunk.Id) == null && world.ThingsOf(ThingKind.Log).Any(t => t.OfTree == tree),
            "the axe cutting through the fallen trunk and leaving a Log", 7);
        await ReleaseGather(held);
        return world.ThingsOf(ThingKind.Log).Single(t => t.OfTree == tree);
    }

    /// <summary>Looks up the named choice on the resource list.</summary>
    private Button? ResourceChoice(string name) => resourceList.FindChild(name, true, false) as Button;

    /// <summary>Waits for the named choice to be ready to click.</summary>
    private async Task<Button> ShownResourceChoice(string name) =>
        (await Until(() => ResourceChoice(name), button => button?.IsVisibleInTree() == true, $"the resource list showing {name}", 3))!;

    /// <summary>
    /// Puts a resource of a kind at an offset from where the player starts, holds right mouse on it until its blow is
    /// heard, and returns it with the point held and where the end of the player's tool, as <paramref name="toolEnd"/>
    /// finds it on the rig, is at that moment.
    /// A stump is of the tree <paramref name="ofTree"/> when one is named, so its trunk does not go by its own id.
    /// </summary>
    private async Task<(Thing Thing, Vector2 Press, Vector3 End)> WorkUntilBlowHeard(Vector2 start, ThingKind kind, Vector2 offset, string sound,
        Func<ActorRig, Vector3> toolEnd, int ofTree = 0) {
        await WarpAndWait(start);
        var thing = Hosted.Add(kind, start + offset, kind == ThingKind.Stone ? World.StonePile : 40);
        thing.OfTree = ofTree;
        await Until(() => view.PropOf(thing.Id) is { Shown: true }, $"the {kind} appearing within reach", 2);
        int soundsBefore = sounds.Played;
        var press = RightPress(thing.Pos);
        await Until(() => sounds.Heard(sound, soundsBefore) && view.PlayerMark != null, $"the player working a {kind} {offset} away and its blow heard", 8);
        return (thing, press, view.PlayerRig.Root.Transform * toolEnd(view.PlayerRig));
    }

    /// <summary>Sets the berries on the hosted bush and waits for its model to draw that count.</summary>
    private async Task ShowBushBerries(Thing bush, BushProp prop, int count) {
        bush.Remaining = count;
        await Until(() => prop.Look.Remaining == count, $"the bush model catching up to {count} berries", 2);
    }

    /// <summary>
    /// Lets go of a held press, then takes away a worked resource with what is left of it and the chips it shed, and the
    /// wood and stone gathered from it beyond what the backpack held before.
    /// </summary>
    private async Task ClearWorked(Thing thing, Vector2? press, int wood, int stone) {
        if (press is Vector2 held) await ReleaseGather(held);
        Settle();
        // A rock sheds chips as it is mined, which land round it.
        RemoveThings(Hosted, t => t == thing || t.Kind == ThingKind.Stump && t.Pos == thing.Pos || t.IsLoose && t.Pos.DistanceTo(thing.Pos) < 4);
        Drop(Hosted, "wood", world.Backpack["wood"] - wood); Drop(Hosted, "stone", world.Backpack["stone"] - stone);
    }
}
