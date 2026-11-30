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
    private readonly bool far;
    private readonly OmniLight3D nearFill, deepFill;
    private readonly FogVolume dust;
    private readonly float directEnergy, fillEnergy;
    private bool lit;

    internal CaveMouthLight(Vector2 mouth, Vector2 inward, bool far) {
        this.far = far;
        Position = new Vector3(mouth.X, 0, mouth.Y);
        Basis = Basis.LookingAt(new Vector3(inward.X, 0, inward.Y), Vector3.Up);
        directEnergy = far ? 8 : 4;
        fillEnergy = far ? 2 : .8f;
        sunlight = new SpotLight3D {
            Position = new Vector3(0, far ? 1.9f : .95f, 1.3f),
            Basis = Basis.LookingAt(new Vector3(0, -.18f, -1), Vector3.Up),
            SpotRange = far ? 12 : 9,
            SpotAngle = far ? 42 : 35,
            SpotAttenuation = 1,
            LightVolumetricFogEnergy = 0,
            LightCullMask = Receivers,
            ShadowEnabled = true,
            ShadowBias = .01f,
            ShadowNormalBias = .02f,
            Visible = false,
        };
        nearFill = Fill(new Vector3(0, far ? 1.2f : .65f, far ? -3.6f : -2.5f), far ? 6.5f : 5);
        deepFill = Fill(new Vector3(0, far ? 1.2f : .65f, far ? -6.5f : -4.8f), far ? 3.8f : 3);
        dust = new FogVolume {
            Shape = RenderingServer.FogVolumeShape.Box,
            Size = far ? new Vector3(4, 2.8f, 11) : new Vector3(3, 1.5f, 8),
            Position = far ? new Vector3(0, 1.4f, -3.5f) : new Vector3(0, .75f, -2.4f),
            Material = DustMaterial,
            Visible = false,
        };
        AddChild(sunlight); AddChild(nearFill); AddChild(deepFill); AddChild(dust);
        shaftLights = far ? new SpotLight3D[3] : [];
        shafts = far ? new CaveSunshaft[3] : [];
        gapLight = far ? new OmniLight3D[3] : [];
        landingLight = far ? new OmniLight3D[3] : [];
        for (int i = 0; i < shaftLights.Length; i++) {
            var gap = CaveBlockage.At + CaveBlockage.Facing * (CaveBlockage.Gap(i) + Vector3.Back * (CaveBlockage.HalfDepth + .04f));
            var direction = Basis * new Vector3(.05f + i * .035f, -.24f - i * .055f, -1);
            shafts[i] = new CaveSunshaft(gap, direction, new Transform3D(Basis, Position), .75f + Thing.Variation(12 + i, 13) * .6f);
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

    internal void Show(float amount, float opening, float fill, Color color, bool showDust) {
        bool visible = amount > .002f && opening > 0;
        if (visible != lit) {
            lit = visible;
            sunlight.Visible = visible;
        }
        dust.Visible = visible && showDust;
        bool bounced = visible && fill > 0;
        nearFill.Visible = deepFill.Visible = bounced;
        float shaftStrength = amount * MathF.Sqrt(opening) * (1 - fill);
        for (int i = 0; i < shafts.Length; i++) {
            shafts[i].Show(visible ? shaftStrength : 0, color);
            bool shaft = visible && shaftStrength > .002f;
            shaftLights[i].Visible = gapLight[i].Visible = landingLight[i].Visible = shaft;
            if (!visible) continue;
            shaftLights[i].LightEnergy = shaftStrength * 2;
            gapLight[i].LightEnergy = shaftStrength * .18f;
            landingLight[i].LightEnergy = shaftStrength * .25f;
            shaftLights[i].LightColor = gapLight[i].LightColor = landingLight[i].LightColor = color;
        }
        if (!visible) return;
        sunlight.LightEnergy = amount * directEnergy * (far ? .3f * opening + .7f * fill : 1);
        sunlight.LightVolumetricFogEnergy = far ? .4f * fill : .8f;
        sunlight.LightColor = color;
        nearFill.LightEnergy = amount * fillEnergy * fill;
        deepFill.LightEnergy = amount * fillEnergy * .45f * fill;
        nearFill.LightColor = deepFill.LightColor = color;
    }
}
