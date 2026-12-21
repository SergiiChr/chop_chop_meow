using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private readonly record struct WorldStrikePose(Vector3 Left, Vector3 Right, Vector3 AxeHead) {
        public WorldStrikePose Lerp(WorldStrikePose to, float weight) =>
            new(Left.Lerp(to.Left, weight), Right.Lerp(to.Right, weight), AxeHead.Lerp(to.AxeHead, weight));
    }

    /// <summary>
    /// The stretch of swing the last frame before contact aims to cover. The hands cover up to 10 cm in 6 ms near
    /// contact, so frames either side of it have to lie this close for the pose between them to be where it was drawn.
    /// </summary>
    private const float ContactStep = .002f;
    /// <summary>The longest stretch of swing the two frames either side of contact may span, allowing for a late frame.</summary>
    private const float ContactStraddle = .01f;

    /// <summary>How many times longer than the last frame the next may take, as a busy machine's frames sometimes do.</summary>
    private const float LateFrame = 4;

    /// <summary>
    /// Slows the game so the next frame covers half the swing left before contact, and no less than
    /// <see cref="ContactStep"/>, even if it takes <see cref="LateFrame"/> times as long as the last one: a few dozen
    /// frames close in on contact however long each takes.
    /// </summary>
    private void SlowTowards(float left) {
        double real = GetProcessDeltaTime() / Engine.TimeScale;
        if (real > 0) Engine.TimeScale = Math.Clamp(Math.Max(left / 2, ContactStep) / (LateFrame * real), .01, 1);
    }

    /// <summary>How many swings <see cref="ObserveWorldStrike"/> takes at most to see two frames close either side of contact.</summary>
    private const int StrikeAttempts = 3;

    private async Task<WorldStrikePose> ObserveWorldStrike(ActorAction action, Camera3D camera) {
        var rig = view.PlayerRig;
        float contact = ActorAnimation.Contact(action);
        WorldStrikePose earlier;
        float earlierTime, step;
        for (int attempt = 1; ; attempt++) {
            await KeyStroke(Key.Space);
            await Until(() => view.PlayerAnimation == action, $"the player starting {action}", 2);
            (earlier, earlierTime) = (DrawnWorldStrike(rig), view.PlayerAnimationTime);
            try {
                await Until(() => {
                    if (view.PlayerAnimation != action) return false;
                    if (view.PlayerAnimationTime >= contact) return true;
                    SlowTowards(contact - view.PlayerAnimationTime);
                    earlierTime = view.PlayerAnimationTime;
                    earlier = DrawnWorldStrike(rig);
                    return false;
                }, $"the player's {action} reaching contact", 3);
            } finally {
                Engine.TimeScale = 1;
            }
            step = view.PlayerAnimationTime - earlierTime;
            if (step <= ContactStraddle) break;
            // A frame drawn far later than LateFrame times the one before it, as a busy runner sometimes draws, carries
            // the swing well past contact. That spoils only this look at the pose, so the same stroke is swung again.
            Require(attempt < StrikeAttempts,
                $"the frames either side of {action}'s contact should lie close in the swing, not {step:0.000} s apart, in {StrikeAttempts} swings");
            await Until(() => !Swings.IsSwing(view.PlayerAnimation), $"the player's {action} recovering", 2);
            if (action == (HostedMe.SweepNext ? ActorAction.SteelAxeSwing : ActorAction.SteelAxeSweep)) await SwingTheOtherStroke(action);
        }

        // The view may crop an arm. It must still draw both original arm meshes, not paint different hands at the lens.
        var arms = AllMeshes(rig.Root).Where(IsArm).ToArray();
        Require(arms.Length == 2 && arms.All(arm => arm.IsVisibleInTree() && (arm.Layers & camera.CullMask) != 0 &&
            arm.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly),
            $"The player's own two arms must draw during {action} in both camera views.");
        Require(!AllMeshes(camera).Any(IsArm), $"The camera must not carry another set of arms for {action}.");
        Require(rig.ToolShown == (action == ActorAction.Attack ? null : "steel_axe"),
            $"The player's own rig must show the right held tool for {action}.");

        // Compare the same beat even when the two render frames straddle it at different times.
        var pose = earlier.Lerp(DrawnWorldStrike(rig), step > 0 ? (contact - earlierTime) / step : 1);
        await Until(() => !Swings.IsSwing(view.PlayerAnimation), $"the player's {action} recovering", 2);
        return pose;
    }

    /// <summary>Swings the axe stroke that alternates with <paramref name="action"/>, so the next press of Space swings it again.</summary>
    private async Task SwingTheOtherStroke(ActorAction action) {
        var other = action == ActorAction.SteelAxeSweep ? ActorAction.SteelAxeSwing : ActorAction.SteelAxeSweep;
        await KeyStroke(Key.Space);
        await Until(() => view.PlayerAnimation == other, $"the player starting {other}", 2);
        await Until(() => !Swings.IsSwing(view.PlayerAnimation), $"the player's {other} recovering", 2);
    }

    private static bool IsArm(MeshInstance3D part) => part.Name == "HumanArmLeft" || part.Name == "HumanArmRight";

    private static WorldStrikePose DrawnWorldStrike(ActorRig rig) => new(rig.Fist(true), rig.Fist(false), rig.AxeHead);

    private static void RequireSharedStrike(WorldStrikePose overhead, WorldStrikePose firstPerson, ActorAction action) {
        float gripGap = Mathf.Max(overhead.Left.DistanceTo(firstPerson.Left), overhead.Right.DistanceTo(firstPerson.Right));
        Require(gripGap < .08f, $"{action} must use the same world arm pose in both views, but the hands differed by {gripGap:0.00} m.");
        if (action == ActorAction.Attack) return;
        float axeGap = overhead.AxeHead.DistanceTo(firstPerson.AxeHead);
        Require(axeGap < .08f, $"{action} must swing the same world blade in both views, but the axe head differed by {axeGap:0.00} m.");
    }

    /// <summary>
    /// Runs a step with the key for the left on screen held (<see cref="NetSwingAim"/>), so a press of Space in it swings
    /// that way: with no key held Space swings the way the body faces, and a body standing by a station it works
    /// faces the station. A swing roots the player, so the key does not walk them while it is asked for or under way.
    /// </summary>
    private Task AimingAtTheSwingAim(Func<Task> step) => Holding(Key.A, step);

    /// <summary>
    /// A wolf hunting <paramref name="guest"/> from <paramref name="at"/>, facing them and howling far longer than the scene
    /// takes, so it stays where it stands until the check ends its howl or a blow does.
    /// </summary>
    private static Wolf HowlingAt(PlayerState guest, Vector2 at) =>
        new() { Pos = at, Target = guest.Id, Heading = (guest.Pos - at).Angle(), Howl = 60, HowlLength = 60 };

    /// <summary>How high on a wolf's back a check clicks it, in metres.</summary>
    private const float WolfBack = .75f;

    /// <summary>Runs a step with a bucket given and selected on the hotbar's last slot, and puts the hotbar back after.</summary>
    private async Task WithBucketSelected(Func<Task> step) {
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        Give(Hosted, Bucket.Item); SetHotbarSlot(Hosted, 8, Bucket.Item);
        try {
            await KeyStroke(Key.Key9);
            await Until(() => world.HotbarItem(8) == Bucket.Item && world.ActiveHotbar == 8 && world.Carried(Bucket.Item) > 0,
                "the bucket selected on the hotbar", 2);
            await step();
        } finally {
            SetHotbarSlot(Hosted, 8, previous);
            Drop(Hosted, Bucket.Item, 1);
            // Restore the hotbar highlight without arming the previous slot's building plan.
            world.SelectHotbar(active);
            await Until(() => world.HotbarItem(8) == previous && world.Carried(Bucket.Item) == Hosted.Carried(Bucket.Item),
                "the original hotbar slot and bucket count restored", 2);
        }
    }

    /// <summary>Does what asks for a swing and returns the way the server swings it, failing when no swing begins.</summary>
    private async Task<Vector2> SwingAimAfter(Func<Task> ask) {
        Require(HostedMe.Swing == null, "no swing should be under way before the next is asked for");
        await ask();
        Vector2? aim = null;
        await Until(() => (aim ??= HostedMe.Swing?.Aim) != null, "the swing beginning", 2);
        return aim!.Value;
    }
}
