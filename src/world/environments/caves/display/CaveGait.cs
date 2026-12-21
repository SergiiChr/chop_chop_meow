using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How one player's figure moves under a low ceiling: it bends over or goes down on hands and knees as the ceiling
/// drops, and its steps follow the ground it covers, so no foot or hand slides.
/// </summary>
internal sealed class CaveGait {
    /// <summary>How fast the figure bends, straightens, goes down and gets up, as shares of the whole move a second.</summary>
    private const float Settle = 3.2f;
    private Vector2 last;
    private bool placed;
    private float bend, crawl, bentDistance, crawlDistance;

    /// <summary>How far the figure is down on hands and knees, from 0 to 1.</summary>
    public float Crawl => crawl;
    /// <summary>Whether the figure is bent or down at all.</summary>
    public bool Low => bend > 0 || crawl > 0;
    /// <summary>Whether a foot landed in the bent walk this frame.</summary>
    public bool FootLanded { get; private set; }
    /// <summary>Where the wrist points a long handle as the elbows move into its swing.</summary>
    public Basis? RightGrip { get; private set; }
    /// <summary>How a weapon drawn in the player's frame turns to clear the ceiling.</summary>
    public Basis WeaponTilt { get; private set; } = Basis.Identity;

    /// <summary>Takes the figure a frame on, to where it stands now under what the ceiling there asks of it.</summary>
    public void Step(Vector2 position, float yaw, CaveStance stance, float dt) {
        FootLanded = false;
        float wantBend = stance == CaveStance.Standing ? 0 : 1, wantCrawl = stance == CaveStance.Crawling ? 1 : 0;
        if (!placed || position.DistanceSquaredTo(last) > 1) (bend, crawl) = (wantBend, wantCrawl);
        else {
            float covered = (position - last).Dot(ActorAnimation.Forward(yaw));
            float walked = bentDistance + covered;
            FootLanded = stance == CaveStance.Bent && CavePoses.BentFootLanded(bentDistance, walked);
            bentDistance = Mathf.PosMod(walked, CavePoses.WalkStride);
            crawlDistance = Mathf.PosMod(crawlDistance + covered, CavePoses.CrawlStride);
            bend = Mathf.MoveToward(bend, wantBend, Settle * dt);
            crawl = Mathf.MoveToward(crawl, wantCrawl, Settle * dt);
        }
        (last, placed) = (position, true);
    }

    /// <summary>
    /// The figure's pose, given the pose it would stand in.
    /// <paramref name="torch"/> and <paramref name="light"/> tell that its left hand holds a torch or a lantern,
    /// <paramref name="flinch"/>, from 0 to 1, how hard it pulls back from a torch that just burned it, and
    /// <paramref name="punch"/>, from 0 to 1, how far its fist is out at a wolf in front of it, toward the point of the
    /// wolf it strikes at, <paramref name="target"/>, in its own frame (<see cref="CrawlBlows.Target"/>).
    /// </summary>
    public Pose Pose(Pose standing, ActorState actor, string? tool, bool torch, bool light, float flinch, float punch, Vector3? target = null) {
        WeaponTilt = Basis.Identity;
        RightGrip = null;
        var low = CavePoses.PoseAt(bentDistance, crawlDistance, 1, crawl, torch, light, flinch, 0);
        if (punch > 0 && crawl > 0) low = CavePoses.Punch(low, punch * crawl, left: torch || light, target);
        var pose = ChopChopMeow.Pose.Lerp(standing, low, Mathf.SmoothStep(0, 1, Math.Max(bend, crawl)));
        if (crawl >= 1) return pose;
        // Bent over, the light stays out in front in the left hand: a lantern hangs from the fist, so the arm lifts
        // it as far as the back leans, to carry it at the height of a torch's flame.
        var holding = torch ? pose with { RaiseL = 30, OutL = 4, ElbowL = 60 }
            : light ? pose with { RaiseL = 10 + 98 * bend, OutL = 11, ElbowL = 54 + 26 * bend } : pose;
        pose = ChopChopMeow.Pose.Lerp(holding, pose, crawl);
        float bent = bend * (1 - crawl);
        if (tool != null && WeaponSwing.ForItem(tool) is { CarriesUpright: true } ready) {
            var guard = ready.BentSwing(pose, 0, out var tilt);
            pose = ChopChopMeow.Pose.Lerp(pose, guard, bent);
            WeaponTilt = Basis.Identity.Slerp(tilt, bent);
        }
        bool working = KeepsGait(actor.Action);
        bool recovering = actor.Blend < 1 && KeepsGait(actor.From);
        if (!working && !recovering) return pose;

        // Keep the gait's hips and boots while the shoulders and arms strike.
        var action = working ? actor.Action : actor.From;
        float time = working ? actor.Time : actor.FromTime;
        var upper = ActorAnimation.PoseAt(action, time, actor.Moving);
        var work = pose with {
            Twist = action == ActorAction.Kindle ? pose.Twist + upper.Twist : upper.Twist * .75f,
            Sway = action == ActorAction.Kindle ? pose.Sway : upper.Sway,
            Grip = upper.Grip,
            RaiseL = upper.RaiseL,
            OutL = upper.OutL,
            ElbowL = upper.ElbowL,
            ArmRollL = upper.ArmRollL,
            RaiseR = upper.RaiseR,
            OutR = upper.OutR,
            ElbowR = upper.ElbowR,
            ArmRollR = upper.ArmRollR,
        };
        if (WeaponSwing.Of(action) is WeaponSwing weapon) {
            work = weapon.BentSwing(work, time, out var tilt);
            WeaponTilt = Basis.Identity.Slerp(tilt, bent);
        } else if (action is not (ActorAction.Attack or ActorAction.TorchSwing or ActorAction.Kindle)) {
            // The long handle runs along the forearm. Shorten the overhead arc so the head stays near waist height.
            float reach = Math.Clamp(upper.RaiseR + upper.ElbowR - work.Lean, 86, 108);
            work = work with { RaiseR = work.Lean + reach - upper.ElbowR };
            if (action != ActorAction.NetSwing) work = ActorAnimation.TwoHanded(work);
            if (working) RightGrip = ArmReach.RightGrip(standing).Slerp(ArmReach.RightGrip(work), bent);
        }
        float weight = Mathf.Lerp(recovering ? 1 : 0, working ? 1 : 0, Mathf.SmoothStep(0, 1, actor.Blend));
        return ChopChopMeow.Pose.Lerp(pose, work, bent * weight);
    }

    private static bool KeepsGait(ActorAction action) => action == ActorAction.Kindle || ActorAnimation.SwingsOnTheMove(action);

    /// <summary>
    /// What the pose alone cannot place: a torch held under the face in a crawl or thrust at a wolf,
    /// <paramref name="punch"/> from 0 to 1 of the way out, and a leg kicking back at one, <paramref name="kick"/> from 0
    /// to 1 of the way out toward the point of the wolf it strikes at, <paramref name="target"/>.
    /// </summary>
    public void Finish(ActorRig rig, bool torch, float flinch, float kick, float punch, Vector3? target = null) {
        if (crawl > 0 || kick > 0) CavePoses.ShowExtras(rig, crawl, torch, flinch, kick, punch, target);
    }
}
