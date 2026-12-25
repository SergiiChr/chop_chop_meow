using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckCampfirePlacementUsesTheCraterFloor() {
        var home = world.Player;
        var spot = new Vector2(16, 190);
        Give(Hosted, world.Data.Buildings[ThingKind.Campfire].Cost);
        await WarpAndWait(new Vector2(15, 189));
        await KeyStroke(Key.B);
        await DoubleClick("build_campfire");
        var pointer = view.Screen(spot, world.WalkingHeight(spot));
        Require(view.TryGroundPoint(view.Screen(spot), out var valley, height: 0) && valley.DistanceTo(spot) < .02f,
            "an explicit valley-height projection should still round-trip on the valley plane");
        Require(view.TryGroundPoint(pointer, out var below, height: 0) && below.DistanceTo(spot) > 2,
            "the pixel above the visible crater tile should meet a different location on the valley plane");
        await Click(pointer);
        var campfire = await Until(() => world.ThingsOf(ThingKind.Campfire).FirstOrDefault(fire => fire.Pos == spot), fire => fire != null,
            "the click building a campfire on the visible crater tile");
        RemoveThings(Hosted, t => t.Id == campfire!.Id);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    private async Task CheckTentRainCoverUsesTheCraterFloor() {
        var home = world.Player;
        var restoreWeather = RestoreWeatherFor(Hosted);
        var spot = VolcanoCrater.Center;
        RainSteps.StartRain(Hosted, Precipitation.Heavy);
        await WarpAndWait(spot + Vector2.Right * 3);
        Give(Hosted, world.Data.Buildings[ThingKind.Tent].Cost);
        var tent = Hosted.Construction.Build(ThingKind.Tent, spot);
        Require(tent != null, "the Tent fits on dry ground at the center of the crater");
        await Until(() => world.Weather.Rain == Precipitation.Heavy && view.PropOf(tent.Id) is { Shown: true },
            "the Tent being drawn in heavy rain at the crater", 3);

        float ground = view.PropOf(tent.Id)!.Root.Position.Y;
        Require(VolcanoCrater.FloorAt(spot) is float crater && Mathf.IsEqualApprox(ground, crater)
            && ground > WorldView.StandsAt(spot).Y + Tent.Ridge, "the Tent stands well above the valley floor");
        var streaks = (MultiMeshInstance3D)view.FindChild("RainStreaks", true, false);
        var material = (ShaderMaterial)streaks.MaterialOverride;
        var roofs = material.GetShaderParameter("tent_roofs").AsVector4Array();
        Require(streaks.Visible && roofs.Take(material.GetShaderParameter("roof_count").AsInt32()).Any(roof =>
            Mathf.IsEqualApprox(roof.X, spot.X) && Mathf.IsEqualApprox(roof.Y, spot.Y) && Mathf.IsEqualApprox(roof.Z, ground)),
            "the visible rain uses the rendered Tent's height for its shelter");

        RemoveThings(Hosted, t => t.Id == tent.Id);
        restoreWeather();
        await WarpAndWait(home);
    }
}
