using System.Linq;
using ChopChopMeow;
using static Checks;
using static SetupSteps;

/// <summary>The far mouth's daylight threshold, night darkness and saved mining progress.</summary>
public static class CaveDaylightChecks {
    public static void Run(GameData data) {
        Test(CheckSunlightStopsAtNightAndFadesAtDawnAndDusk);
        Test(CheckGapsAdmitDaylightOnlyDuringTheFinalThirtyStone);
        Test(CheckShaftsAppearOneAtATime);
        Test(CheckSavedShaftSequenceRestores, data);
        Test(CheckTheSavedDepositRestoresItsDaylightOpening, data);
        Test(CheckExactlyThirtyStoneRestoresTheFirstShafts, data);
    }

    private static void CheckSunlightStopsAtNightAndFadesAtDawnAndDusk() {
        const float sunset = .6f;
        Require(CaveDaylight.Sunlight(0, sunset) == 0 && CaveDaylight.Sunlight(sunset, sunset) == 0
            && CaveDaylight.Sunlight(.75f, sunset) == 0, "neither cave mouth may receive sunlight at night");
        Require(CaveDaylight.Sunlight(.3f, sunset) == 1, "the open mouths must receive full daylight at noon");
        Require(CaveDaylight.Sunlight(.01f, sunset) is > 0 and < 1
            && CaveDaylight.Sunlight(.59f, sunset) is > 0 and < 1, "daylight must fade at dawn and dusk");
    }

    private static void CheckGapsAdmitDaylightOnlyDuringTheFinalThirtyStone() {
        Require(CaveDaylight.FarOpening(100) == 0 && CaveDaylight.FarOpening(31) == 0,
            "the far passage must receive no daylight before the final thirty stone");
        Require(CaveDaylight.FarOpening(30) > 0 && CaveDaylight.FarOpening(29) > CaveDaylight.FarOpening(30) && CaveDaylight.FarOpening(15) > CaveDaylight.FarOpening(29)
            && CaveDaylight.FarOpening(1) > CaveDaylight.FarOpening(15), "more open gaps must progressively admit more daylight");
        Require(CaveDaylight.FarFill(1, 10, CaveBlockage.CollapseSeconds) == 0
            && CaveDaylight.FarFill(0, 0, CaveBlockage.CollapseSeconds) == 0
            && CaveDaylight.FarFill(0, CaveBlockage.CollapseSeconds, CaveBlockage.CollapseSeconds) == 1,
            "the local passage must fill with daylight only as the final collapse settles");
    }

    private static void CheckShaftsAppearOneAtATime() {
        Require(CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(31), 0) == 0,
            "no shaft may appear before the final thirty stone");
        Require(CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(30), 0) > 0
            && CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(30), 1) == 0
            && CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(30), 2) == 0,
            "only the first shaft must appear at thirty stone");
        Require(CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(21), 1) == 0
            && CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(20), 1) > 0,
            "the second shaft must appear at twenty stone");
        Require(CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(11), 2) == 0
            && CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(10), 2) > 0,
            "the third shaft must appear at ten stone");
    }

    private static void CheckSavedShaftSequenceRestores(GameData data) {
        var world = new World(data, false);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 30);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        foreach (int remaining in new[] { 30, 20, 10 }) {
            stone.Remaining = remaining;
            string saved = world.Serialize();
            stone.Remaining = 31;
            world.Deserialize(saved);
            stone = world.Things.Single(CaveBlockage.Is);
            int count = Enumerable.Range(0, 3).Count(index => CaveDaylight.ShaftOpening(CaveDaylight.FarOpening(stone.Remaining), index) > 0);
            Require(count == (remaining == 30 ? 1 : remaining == 20 ? 2 : 3),
                "a saved deposit must restore its exact one-, two- or three-shaft stage");
        }
    }

    private static void CheckExactlyThirtyStoneRestoresTheFirstShafts(GameData data) {
        var world = new World(data, false);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 30);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        string saved = world.Serialize();
        stone.Remaining = 31;
        world.Deserialize(saved);
        stone = world.Things.Single(CaveBlockage.Is);
        Require(stone.Remaining == 30 && CaveDaylight.FarOpening(stone.Remaining) > 0,
            "a save at exactly thirty stone must restore the first faint shafts");
    }

    private static void CheckTheSavedDepositRestoresItsDaylightOpening(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        for (int i = 0; i < 18; i++) world.Gather(stone, 3);
        Require(stone.Remaining == 28, "actual mining must reach the first opening below thirty stone");
        string saved = world.Serialize();
        world.Gather(stone, 3);
        var loaded = new World(data, false);
        loaded.Deserialize(saved);
        stone = loaded.Things.Single(CaveBlockage.Is);
        Require(stone.Remaining == 28 && CaveDaylight.FarOpening(stone.Remaining) > 0,
            "loading must restore the partially opened daylight gaps");
        for (int i = 0; i < 7; i++) loaded.Gather(stone, 3);
        loaded.Tick(CaveBlockage.CollapseSeconds / 2);
        float fill = CaveDaylight.FarFill(stone.Remaining, loaded.Time - stone.Progress, CaveBlockage.CollapseSeconds);
        saved = loaded.Serialize();
        loaded.Tick(CaveBlockage.CollapseSeconds);
        loaded.Deserialize(saved);
        stone = loaded.Things.Single(CaveBlockage.Is);
        Require(fill is > 0 and < 1
            && CaveDaylight.FarFill(stone.Remaining, loaded.Time - stone.Progress, CaveBlockage.CollapseSeconds) == fill,
            "loading mid-collapse must restore exactly the daylight fill held in the shared clock and final mining time");
    }
}
