using ChopChopMeow;
using Godot;
using static Checks;

public static class ValleyCaveChecks {
    public static void Run() {
        Test(CheckValleyTunnelsStayBehindTheCliffs);
        Test(CheckAllFiveSurfaceDensLeadToCrawlPassages);
        Test(CheckTheEntrancePassageStaysBentOverToTheCampfire);
    }

    private static void CheckValleyTunnelsStayBehindTheCliffs() {
        var layout = ValleyCaves.Layout;
        Require(layout.Passages.Length > 0, "the valley map should have cave passages");
        foreach (var passage in layout.Passages) {
            var a = layout.Nodes[passage.Start];
            var b = layout.Nodes[passage.End];
            for (int sample = 0; sample <= 12; sample++) {
                var at = a.Lerp(b, sample / 12f);
                Require(Terrain.FromMountains(new Vector2(at.X, at.Z)) < 0,
                    $"the tunnel at {at.X:0.0}, {at.Z:0.0} should stay behind the cliff wall");
            }
        }
    }

    private static void CheckAllFiveSurfaceDensLeadToCrawlPassages() {
        var layout = ValleyCaves.Layout;
        var dens = ValleyCaves.DenMouths;
        Require(dens.Length == WolfPatrols.Dens.Length, "every existing wolf den should open onto the cave network");
        for (int i = 0; i < dens.Length; i++) {
            var den = dens[i];
            var inside = layout.Nodes[den.Inside];
            var ground = new Vector2(inside.X, inside.Z);
            Require(den.Surface == WolfPatrols.Dens[i].Mouth && Terrain.FromMountains(den.Surface) > 0 &&
                (ground - den.Surface).Dot(WolfPatrols.Dens[i].Face) < 0,
                $"den {i + 1} should keep its existing mouth and have the cave behind it");
            Require(float.IsFinite(layout.Distance(new CaveLocation(0, 0), den.Inside)),
                $"the entrance should have an underground route to den {i + 1}");
            foreach (var passage in layout.Passages)
                if (passage.Start == den.Inside || passage.End == den.Inside)
                    Require(passage.Height == CaveHeight.Crawling, $"every approach to den {i + 1} should require crawling");
        }
    }

    private static void CheckTheEntrancePassageStaysBentOverToTheCampfire() {
        var layout = ValleyCaves.Layout;
        int node = ValleyCaves.EntryMouth.Inside, campfire = ValleyCaves.Campfire;
        int legs = 0;
        foreach (var passage in layout.Passages) {
            if (passage.Height != CaveHeight.BentOver) continue;
            Require(passage.Start == node, "the bent-over passage should be continuous");
            node = passage.End;
            legs++;
        }
        Require(legs > 0 && node == campfire, "the bent-over passage should run all the way from X1 to the campfire");
    }
}
