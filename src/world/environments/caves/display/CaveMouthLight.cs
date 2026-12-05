using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shadowed sunlight through a mouth, dust confined to its passage, and the light bounced inside it.</summary>
internal sealed partial class CaveMouthLight : Node3D {
    internal const uint Layer = 1u << 17;
    private const uint Receivers = Layer | FirstPersonCamera.HeadLayer | LanternShape.TrimLayer | LanternShape.EndsLayer;
    private static readonly FogMaterial DustMaterial = new() { Density = .003f, Albedo = new Color(.9f, .9f, .9f), Emission = Colors.Black };
    private readonly SpotLight3D sunlight;
    private readonly SpotLight3D[] shaftLights;
    private readonly CaveSunshaft[] shafts;
    private readonly OmniLight3D[] gapLight, landingLight;
    private readonly MeshInstance3D outside;
    private readonly ShaderMaterial outsideMaterial = new() { Shader = ExitDaylight };
    private readonly Mesh openingMesh;
    private readonly Mesh? wideMesh, linedMesh;
    private readonly OmniLight3D thresholdLight;
    private static readonly StringName Radiance = "radiance", Sill = "sill", Lined = "lined";
    private static readonly Shader ExitDaylight = GD.Load<Shader>("res://assets/environment/cave/exit_daylight.gdshader");
    private readonly bool far;
    private readonly OmniLight3D nearFill, deepFill;
    private readonly FogVolume? dust;
    private readonly float directEnergy, fillEnergy;
    private bool lit;

    internal CaveMouthLight(Vector2 mouth, Vector2 inward, Mesh openingMesh, Mesh? wideMesh = null, bool far = false, float skyDepth = .12f, Mesh? linedMesh = null) {
        this.far = far;
        Position = new Vector3(mouth.X, 0, mouth.Y);
        Basis = Basis.LookingAt(new Vector3(inward.X, 0, inward.Y), Vector3.Up);
        this.openingMesh = openingMesh;
        this.wideMesh = wideMesh;
        this.linedMesh = linedMesh;
        outside = new MeshInstance3D {
            Name = "CaveOpening",
            Mesh = openingMesh,
            MaterialOverride = outsideMaterial,
            Position = Vector3.Back * (far ? -BadlandsPortal.DaylightDepth : -skyDepth),
            Rotation = Vector3.Up * Mathf.Pi,
            ExtraCullMargin = 5,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(outside);
        thresholdLight = Fill(new Vector3(0, 1.35f, -1.1f), 3.5f);
        thresholdLight.ShadowEnabled = false;
        AddChild(thresholdLight);
        directEnergy = far ? 8 : 4;
        fillEnergy = far ? 2 : .8f;
        sunlight = new SpotLight3D {
            Position = new Vector3(0, far ? 1.9f : .95f, 1.3f),
            Basis = Basis.LookingAt(new Vector3(0, -.18f, -1), Vector3.Up),
            SpotRange = far ? 12 : 9,
            SpotAngle = far ? 42 : 35,
            SpotAttenuation = 1,
            LightVolumetricFogEnergy = far ? 0 : .8f,
            LightCullMask = Receivers,
            ShadowEnabled = true,
            ShadowBias = .01f,
            ShadowNormalBias = .02f,
            Visible = false,
        };
        nearFill = Fill(new Vector3(0, far ? 1.2f : .65f, far ? -3.6f : -2.5f), far ? 6.5f : 5);
        deepFill = Fill(new Vector3(0, far ? 1.2f : .65f, far ? -6.5f : -4.8f), far ? 3.8f : 3);
        if (!far) {
            dust = new FogVolume {
                Shape = RenderingServer.FogVolumeShape.Box,
                Size = new Vector3(3, 1.5f, 8),
                Position = new Vector3(0, .75f, -2.4f),
                Material = DustMaterial,
                Visible = false,
            };
            AddChild(dust);
        }
        AddChild(sunlight); AddChild(nearFill); AddChild(deepFill);
        shaftLights = far ? new SpotLight3D[3] : [];
        shafts = far ? new CaveSunshaft[3] : [];
        gapLight = far ? new OmniLight3D[3] : [];
        landingLight = far ? new OmniLight3D[3] : [];
        // The bend changed the entrance, not the direction of the gaps in the blocking stone.
        var blockedBack = ValleyCaves.FarSideBack;
        var blockedWay = Basis.LookingAt(new Vector3(blockedBack.X, 0, blockedBack.Y), Vector3.Up);
        for (int i = 0; i < shaftLights.Length; i++) {
            var (gapIndex, ray, reach) = i switch {
                0 => (0, new Vector3(.28f, -.2f, -1), 5.5f),
                1 => (2, new Vector3(.25f, -.75f, -1), 4.5f),
                _ => (1, new Vector3(-.95f, -.7f, -1), 3f),
            };
            var gap = CaveBlockage.At + CaveBlockage.Facing * (CaveBlockage.Gap(gapIndex) + Vector3.Back * (CaveBlockage.HalfDepth + .04f));
            var direction = blockedWay * ray;
            shafts[i] = new CaveSunshaft(gap, direction, new Transform3D(Basis, Position), .75f + Thing.Variation(12 + gapIndex, 13) * .6f, reach);
            AddChild(shafts[i]);
            shaftLights[i] = new SpotLight3D {
                Position = shafts[i].Position,
                Basis = shafts[i].Basis,
                SpotRange = Math.Max(.5f, shafts[i].Length + .5f),
                SpotAngle = 1.8f,
                SpotAttenuation = 1,
                LightVolumetricFogEnergy = 0,
                LightCullMask = Receivers,
                ShadowEnabled = true,
                ShadowBias = .005f,
                ShadowNormalBias = .01f,
                Visible = false,
            };
            AddChild(shaftLights[i]);
            gapLight[i] = Fill(shafts[i].Position, 1.4f);
            landingLight[i] = Fill(shafts[i].Position - shafts[i].Basis.Z * Math.Max(0, shafts[i].Length - .1f), 1);
            AddChild(gapLight[i]); AddChild(landingLight[i]);
        }
    }

    internal bool Lit => lit;

    internal static void Warm(Node3D warm) {
        warm.AddChild(new FogVolume { Shape = RenderingServer.FogVolumeShape.Box, Size = Vector3.One * .1f, Material = DustMaterial });
        warm.AddChild(new MeshInstance3D {
            Mesh = new QuadMesh { Size = Vector2.One * .1f },
            MaterialOverride = new ShaderMaterial { Shader = ExitDaylight },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        CaveSunshaft.Warm(warm);
    }

    /// <summary>Adds cave daylight only to ordinary geometry, preserving separate head and lantern layers.</summary>
    internal static void Receive(Node root) {
        if (root is GeometryInstance3D part && (part.Layers & 1) != 0) part.Layers |= Layer;
        for (int i = 0; i < root.GetChildCount(); i++) Receive(root.GetChild(i));
    }

    private static OmniLight3D Fill(Vector3 at, float reach) => new() {
        Position = at,
        OmniRange = reach,
        OmniAttenuation = 1.6f,
        ShadowEnabled = true,
        ShadowBias = .01f,
        ShadowNormalBias = .02f,
        LightVolumetricFogEnergy = 0,
        LightCullMask = Receivers,
        Visible = false,
    };

    internal void Show(float amount, float opening, float fill, Color color, bool underground, float shaftAmount = 0,
        bool wide = false, float topOpening = 1, bool lined = false) {
        bool visible = amount > .002f && opening > 0 && topOpening > 0;
        if (visible != lit) {
            lit = visible;
            sunlight.Visible = visible;
        }
        if (dust != null) dust.Visible = visible && underground;
        outside.Visible = thresholdLight.Visible = underground && visible && fill > 0;
        if (outside.Visible) {
            var mesh = lined && linedMesh != null ? linedMesh : wide && wideMesh != null ? wideMesh : openingMesh;
            if (outside.Mesh != mesh) outside.Mesh = mesh;
            float crown = mesh.GetAabb().End.Y;
            float sill = topOpening < 1 ? crown * (1 - topOpening) : -1;
            // The sky stays bright through a small gap. Only the light entering the passage fades.
            float daylight = amount * fill;
            outsideMaterial.SetShaderParameter(Radiance, new Vector3(color.R, color.G, color.B) * daylight);
            outsideMaterial.SetShaderParameter(Sill, sill);
            outsideMaterial.SetShaderParameter(Lined, lined);
            thresholdLight.LightColor = color;
            thresholdLight.LightEnergy = daylight * topOpening * 1.25f;
            float height = sill < 0 ? crown * .55f : (sill + crown) * .5f;
            thresholdLight.Position = new Vector3(0, height, -1.1f);
            sunlight.Position = new Vector3(0, sill < 0 ? (far ? 1.9f : .95f) : height, 1.3f);
        }
        bool bounced = visible && fill > 0;
        nearFill.Visible = deepFill.Visible = bounced;
        for (int i = 0; i < shafts.Length; i++) {
            float shaftStrength = shaftAmount * MathF.Sqrt(CaveDaylight.ShaftOpening(opening, i)) * (1 - fill);
            shafts[i].Show(shaftStrength, color);
            bool shaft = shaftStrength > .002f;
            shaftLights[i].Visible = gapLight[i].Visible = landingLight[i].Visible = shaft;
            if (!shaft) continue;
            shaftLights[i].LightEnergy = shaftStrength * 2;
            gapLight[i].LightEnergy = shaftStrength * .18f;
            landingLight[i].LightEnergy = shaftStrength * .25f;
            shaftLights[i].LightColor = gapLight[i].LightColor = landingLight[i].LightColor = color;
        }
        if (!visible) return;
        amount *= topOpening;
        sunlight.LightEnergy = amount * directEnergy * (far ? .3f * opening + .7f * fill : 1);
        sunlight.LightColor = color;
        nearFill.LightEnergy = amount * fillEnergy * fill;
        deepFill.LightEnergy = amount * fillEnergy * .45f * fill;
        nearFill.LightColor = deepFill.LightColor = color;
    }
}
