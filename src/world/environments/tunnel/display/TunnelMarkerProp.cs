using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A survey board, charge mark or the end of the rope that lights the whole tunnel's charges.</summary>
internal sealed class TunnelMarkerProp : Prop {
    private static readonly Material Timber = Wood("715643");
    private static readonly Material Paint = Mat("dd954e", .76f);
    private static readonly Material Chalk = Mat("d1a465", .91f);
    private static readonly Material Socket = Stone("252221");
    private static readonly Material ChippedRock = Stone("79706b");
    private static readonly Material Rope = Cloth("b4a187");
    private static readonly Material Plan = Mat("d6bd86", .9f);
    private static readonly Material Spark = new StandardMaterial3D {
        AlbedoColor = new Color("ffd084"),
        EmissionEnabled = true,
        Emission = new Color("ff9517"),
        EmissionEnergyMultiplier = 6,
    };
    private readonly Node3D? charge, marking, spark;
    private const float BoardX = -2.06f;
    private static readonly Aabb SpotPick = new(new Vector3(-.23f, TunnelTerrain.ChargeHeight - .22f, -.26f), new Vector3(.46f, .44f, .39f));
    private static readonly Aabb BoardPick = new(new Vector3(BoardX - .45f, 0, -.23f), new Vector3(.9f, .91f, .45f));

    internal TunnelMarkerProp(ThingKind kind) {
        float heading = Mathf.Atan2(TunnelTerrain.Inward.X, TunnelTerrain.Inward.Y);
        Body.Rotation = new Vector3(0, heading, 0);
        if (kind == ThingKind.Tunnel) {
            const float x = BoardX;
            Box(Body, new Vector3(.10f, .82f, .11f), new Vector3(x - .245f, .41f, 0), Timber);
            Box(Body, new Vector3(.10f, .82f, .11f), new Vector3(x + .245f, .41f, 0), Timber);
            Box(Body, new Vector3(.73f, .41f, .09f), new Vector3(x, .67f, -.04f), Timber,
                new Vector3(9, 0, 0));
            Box(Body, new Vector3(.53f, .28f, .016f), new Vector3(x, .676f, -.09f), Plan, new Vector3(9, 0, 0));
            for (int i = 0; i < 6; i++) {
                float angle = i * Mathf.Pi / 5;
                Box(Body, new Vector3(.070f, .014f, .014f),
                    new Vector3(x + .13f * Mathf.Cos(angle), .627f + .13f * Mathf.Sin(angle), -.109f), Timber,
                    new Vector3(9, 0, Mathf.RadToDeg(angle) + 90));
            }
        } else if (kind == ThingKind.TunnelSpot) {
            Body.Basis = Basis.LookingAt(WorldView.To3(-TunnelTerrain.Side), Vector3.Up);
            var socket = Pivot(Body, new Vector3(0, TunnelTerrain.ChargeHeight, -.019f));
            socket.Name = "ChargeSpotMarker";
            Cylinder(socket, .155f, .131f, .082f, new Vector3(0, 0, .039f), ChippedRock, new Vector3(-90, 0, 0), 9);
            Cylinder(socket, .113f, .112f, .018f, new Vector3(0, 0, -.008f), Socket, new Vector3(-90, 0, 0), 8);
            marking = Pivot(socket, new Vector3(.205f, 0, -.031f));
            Box(marking, new Vector3(.16f, .025f, .014f), Vector3.Zero, Chalk, new Vector3(0, 0, 42));
            Box(marking, new Vector3(.16f, .025f, .014f), new Vector3(0, 0, -.006f), Chalk, new Vector3(0, 0, -42));

            // The cylindrical body sits in the rock, with just its cap and stub facing into the tunnel.
            charge = Pivot(socket, new Vector3(0, 0, .19f));
            charge.Name = "PlacedCharge";
            charge.RotationDegrees = new Vector3(-90, 0, 0);
            Add(charge, ItemShape.Piece(Explosives.Item), ItemShape.Material(Explosives.Item, "")!, Vector3.Zero);
        } else {
            Box(Body, new Vector3(.29f, .12f, .27f), new Vector3(0, .065f, 0), Timber);
            Box(Body, new Vector3(.23f, .035f, .22f), new Vector3(0, .14f, 0), Paint);
            for (int i = 0; i < 5; i++) {
                Box(Body, new Vector3(.034f, .034f, .21f), new Vector3((i - 2) * .027f, .043f, -.16f - i * .11f),
                    Rope, new Vector3(i * 4, i % 2 == 0 ? 13 : -10, 0));
            }
            Box(Body, new Vector3(.034f, .12f, .035f), new Vector3(.035f, .193f, -.04f), Rope, new Vector3(18, 0, -14));
            spark = Sphere(Body, .032f, new Vector3(.035f, .25f, -.04f), Spark, null, 6);
            spark.Visible = false;
        }
    }

    internal bool Pick(Vector3 origin, Vector3 direction, out float hit) {
        var into = Body.GlobalTransform.AffineInverse();
        return WorldView.RayBox(into * origin, into.Basis * direction, Kind == ThingKind.TunnelSpot ? SpotPick : BoardPick, out hit);
    }

    internal static Node3D Icon() {
        var root = new Node3D { Rotation = Vector3.Up * Mathf.DegToRad(30) };
        // Put the completed mouth at the icon's origin, not at its place in the world.
        var surface = Vertex(Surface.Stone, .91f);
        surface.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        Add(root, TunnelShape.Portal(0, true, true, true), surface, -WorldView.To3(TunnelTerrain.ValleyEnd));
        return root;
    }

    internal void ShowFuse(float seconds, float time) {
        if (spark == null) return;
        bool lit = seconds > 0;
        if (spark.Visible != lit) spark.Visible = lit;
        if (!lit) return;
        float left = seconds / Explosives.FuseSeconds;
        spark.Position = new Vector3(.035f, .16f + .09f * left, -.04f - .03f * left);
        spark.Scale = Vector3.One * (1 + .33f * Mathf.Sin(time * 43));
    }

    internal void ShowCharge(bool supplied) {
        if (charge != null && charge.Visible != supplied) charge.Visible = supplied;
        if (marking != null && marking.Visible == supplied) marking.Visible = !supplied;
    }
}
