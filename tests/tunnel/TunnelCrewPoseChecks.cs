using ChopChopMeow;
using Godot;
using static Checks;

internal static class TunnelCrewPoseChecks {
    internal static void Run() {
        Test(CheckTheShovelBitesTheRubbleAndTurnsBeforeTheThrow);
        Test(CheckTheHandsMeetTheStoneAndTheThrownStoneMeetsItsPile);
        Test(CheckTheShovelTurnsSmoothlyOverPlantedBoots);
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
        rig.Show(ActorAnimation.TunnelLift(TunnelCrewView.Pick, stone), null, false);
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
        var contact = new Vector3(.02f, .18f, .91f);
        foreach (float side in (float[])[-1, 1]) {
            Vector3 before = default, heel = default, toe = default;
            for (int frame = 0; frame < 96; frame++) {
                rig.Show(ActorAnimation.TunnelScoop(frame / 96f, contact, side), "steel_shovel", false);
                var front = rig.BootSole(true).Heel;
                var back = rig.BootSole(false).Toe;
                if (frame == 0) (heel, toe) = (front, back);
                else Require(before.DistanceTo(rig.ShovelTip) < .24f,
                    $"the shovel must turn without jumping on frame {frame}, but moved {before.DistanceTo(rig.ShovelTip):.00} m");
                Require(front.DistanceTo(heel) < .05f && back.DistanceTo(toe) < .05f,
                    $"the boots must remain on their supports on frame {frame}");
                before = rig.ShovelTip;
            }
        }
        rig.Root.Free();
    }

}
