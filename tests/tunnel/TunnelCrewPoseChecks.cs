using ChopChopMeow;
using Godot;
using static Checks;

internal static class TunnelCrewPoseChecks {
    internal static void Run(GameData data) {
        Test(CheckTheShovelBitesTheRubbleAndTurnsBeforeTheThrow);
        Test(CheckTheHandsMeetTheStoneAndTheThrownStoneMeetsItsPile);
        Test(CheckTheShovelTurnsSmoothlyOverPlantedBoots);
        Test(CheckTheAirborneStoneDoesNotFollowTheWorker);
        Test(CheckTheCrewKeepsItsPoseThroughStepsAndPickups, data);
        Test(CheckTheHammerMeetsEachBrickCourse, data);
    }

    private static void CheckTheHammerMeetsEachBrickCourse(GameData data) {
        var rig = new ActorRig(ActorSkin.Worker);
        var worker = new Worker { WorkState = WorkerWorkState.Hammering };
        var site = new Thing { Kind = ThingKind.Tunnel, TunnelStage = TunnelStage.BuildLining };
        Require(ActorAnimation.WorkerAction(worker, site, true, data) == ActorAction.Hammer,
            "a corrected position must not interrupt a mason during a stroke");
        worker.WorkState = WorkerWorkState.TunnelStepping;
        Require(ActorAnimation.WorkerAction(worker, site, false, data) == ActorAction.Walk,
            "a mason must keep walking between position updates");
        float duration = ActorAnimation.Duration(ActorAction.Hammer);
        float impact = duration * ActorAnimation.StrikeShare(ActorAction.Hammer)!.Value;
        foreach (float along in (float[])[3.6f, 4.2f, 4.8f]) {
            var stand = TunnelTerrain.At(along, TunnelTerrain.WideHalfWidth - .88f);
            var brick = TunnelProject.LiningStrike(stand);
            var flat = new Vector2(brick.X, brick.Z);
            var local = new Vector3(0, brick.Y, flat.DistanceTo(stand));
            var aim = new ActorAnimation.BlowAim { Mark = local };
            rig.Show(ActorAnimation.PoseAt(ActorAction.Hammer, impact, false, aim), "steel_hammer", false);
            Require(rig.Holds(ActorRig.HammerFace).DistanceTo(local) < .1f,
                $"the hammer must meet the brick at {local}, got {rig.Holds(ActorRig.HammerFace)}");
        }
        rig.Root.Free();
    }

    private static void CheckTheShovelBitesTheRubbleAndTurnsBeforeTheThrow() {
        var rig = new ActorRig(ActorSkin.Worker);
        var target = new Vector3(.02f, .18f, .91f);
        foreach (float side in (float[])[-1, 1]) {
            var scoop = ActorAnimation.TunnelScoop(TunnelCrewView.Scoop, target, side);
            rig.Show(scoop, "steel_shovel", false);
            Require(rig.ShovelTip.DistanceTo(target) < .16f, $"the shovel must touch rubble at the scoop, saw {rig.ShovelTip}");
            var toss = ActorAnimation.TunnelScoop(TunnelCrewView.Release, target, side);
            rig.Show(toss, "steel_shovel", false);
            Require(toss.Twist * side > 60 && rig.ShovelLoad.Y > .55f && rig.ShovelTip.X * side > .45f,
                $"the blade should turn out over the chosen hip before release, saw {rig.ShovelTip}");
        }
        rig.Root.Free();
    }

    private static void CheckTheHandsMeetTheStoneAndTheThrownStoneMeetsItsPile() {
        var rig = new ActorRig(ActorSkin.Worker);
        var stone = new Vector3(0, .16f, .5f);
        rig.Show(ActorAnimation.LiftRock(TunnelCrewView.Pick, stone, TunnelCrewView.Pick), null, false);
        var hold = (rig.Fist(true) + rig.Fist(false)) * .5f;
        Require(hold.DistanceTo(stone) < .12f, $"both hands should close on the stone in the pile, saw {hold}");
        rig.Root.Free();

        var release = new Vector3(.65f, .88f, -.2f);
        var pile = new Vector3(.48f, .16f, -1.2f);
        var between = TunnelCrewView.Flight(release, pile, .5f);
        Require(TunnelCrewView.Flight(release, pile, 0).IsEqualApprox(release)
            && TunnelCrewView.Flight(release, pile, 1).IsEqualApprox(pile)
            && between.Y > release.Y, "the airborne stone should leave the blade, arc up, and meet the pile");
    }

    private static void CheckTheShovelTurnsSmoothlyOverPlantedBoots() {
        var rig = new ActorRig(ActorSkin.Worker);
        float[] reaches = [.69f, .91f, 1.06f];
        foreach (float reach in reaches)
            foreach (float side in (float[])[-1, 1]) {
                Vector3 before = default, heel = default, toe = default, gripL = default, gripR = default;
                for (int frame = 0; frame <= 96; frame++) {
                    // The face can move a little as other shovels clear it during this stroke.
                    var contact = new Vector3(.02f, .18f, reach + frame * .0015f);
                    rig.Show(ActorAnimation.TunnelScoop(frame / 96f, contact, side), "steel_shovel", false);
                    var front = rig.BootSole(true).Heel;
                    var back = rig.BootSole(false).Toe;
                    var left = rig.Fist(true);
                    var right = rig.Fist(false);
                    if (frame == 0) (heel, toe) = (front, back);
                    else {
                        Require(before.DistanceTo(rig.ShovelTip) < .24f,
                            $"the shovel must turn without jumping on frame {frame}, but moved {before.DistanceTo(rig.ShovelTip):.00} m");
                        Require(gripL.DistanceTo(left) < .15f && gripR.DistanceTo(right) < .15f,
                            $"the hands must hold the turning shaft without jumping on frame {frame}, moved {gripL.DistanceTo(left):.00} m and {gripR.DistanceTo(right):.00} m");
                    }
                    Require(front.DistanceTo(heel) < .05f && back.DistanceTo(toe) < .05f,
                        $"the boots must remain on their supports on frame {frame}");
                    (before, gripL, gripR) = (rig.ShovelTip, left, right);
                }
            }
        rig.Root.Free();
    }

    private static void CheckTheAirborneStoneDoesNotFollowTheWorker() {
        var blade = new Vector3(10.7f, .9f, 12.2f);
        var pile = new Vector3(10.5f, .2f, 11.1f);
        var toss = new TunnelCrewView.Toss(blade, pile);
        var start = new Transform3D(Basis.Identity, new Vector3(10, 0, 12));
        var moved = new Transform3D(new Basis(Vector3.Up, .6f), new Vector3(9.4f, 0, 12.1f));
        Require((start * toss.In(start, 0)).DistanceTo(blade) < .001f, "the airborne stone must start on the shovel blade");
        Require((moved * toss.In(moved, .5f)).DistanceTo(start * toss.In(start, .5f)) < .001f,
            "the stone must stay on its arc even if the worker walks or turns after release");
        Require((moved * toss.In(moved, 1)).DistanceTo(pile) < .001f, "the stone must land where the pile was at release");
    }

    private static void CheckTheCrewKeepsItsPoseThroughStepsAndPickups(GameData data) {
        var site = new Thing { Kind = ThingKind.Tunnel };
        var worker = new Worker { WorkState = WorkerWorkState.TunnelShoveling, TunnelPile = 1 };
        Require(ActorAnimation.WorkerAction(worker, site, true, data) == ActorAction.Dig,
            "a position correction at the face must keep the worker shovelling");
        worker.WorkState = WorkerWorkState.TunnelStepping;
        Require(ActorAnimation.WorkerAction(worker, site, false, data) == ActorAction.Walk,
            "the step should continue between movement updates");

        worker.WorkState = WorkerWorkState.TunnelPicking;
        Require(ActorAnimation.WorkerAction(worker, site, true, data) == ActorAction.PickUp,
            "a position correction must not interrupt a pickup");
        var state = new ActorState { Action = ActorAction.PickUp };
        var rig = new ActorRig(ActorSkin.Worker);
        var stone = new Vector3(0, .18f, .5f);
        rig.Show(state.AtWork(ActorAnimation.LiftRock(.99f, stone, TunnelCrewView.Pick)), null, false);
        var lastGrip = rig.Fist(true);
        worker.TunnelPile = 0;
        worker.Bag.Add("stone", Worker.BagStack);
        var carry = ActorAnimation.WorkerAction(worker, site, false, data);
        Require(carry == ActorAction.Carry, "the load should be visible as soon as the stone enters the bag");
        state.Update(worker.Pos, carry, worker.Pos, 1f / 60);
        rig.Show(state.Pose, null, false);
        Require(lastGrip.DistanceTo(rig.Fist(true)) < .035f,
            "the carrier must leave the pickup with their hands still around the load");
        rig.Root.Free();
    }
}
