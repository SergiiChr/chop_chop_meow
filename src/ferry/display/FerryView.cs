using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the ferries, and tells where whoever rides one or crosses its ramp stands on it as drawn.</summary>
internal sealed class FerryView {
    private readonly Node3D scene;
    private readonly Dictionary<int, FerryModel> shown = new();
    private readonly Stack<FerryModel> spare = new();
    private readonly List<int> gone = new();
    /// <summary>Metres a hopping worker rises over the straight line between the ramp's tip and the water.</summary>
    private const float HopRise = .26f;

    /// <summary>Builds the first ferry while the world loads, so one sailing in draws at once.</summary>
    internal FerryView(Node3D scene) {
        this.scene = scene;
        spare.Push(New());
    }

    private FerryModel New() {
        var model = new FerryModel();
        model.Root.Visible = false;
        scene.AddChild(model.Root);
        return model;
    }

    /// <summary>Places every ferry in view on the sea at this tide, with its ramp where its landing has it.</summary>
    internal void Sync(World world, float dt, float seaLevel, bool still, Func<Vector2, bool> draws) {
        gone.Clear();
        foreach (int id in shown.Keys) if (world.Ferries.Find(id) == null) gone.Add(id);
        foreach (int id in gone) { shown[id].Root.Visible = false; spare.Push(shown[id]); shown.Remove(id); }
        foreach (var ferry in world.Ferries.Fleet) {
            if (!shown.TryGetValue(ferry.Id, out var model)) {
                model = spare.Count > 0 ? spare.Pop() : New();
                shown[ferry.Id] = model;
            }
            // It is drawn where the game last had it along its lane.
            var (at, bow) = world.Ferries.PoseAt(ferry, ferry.Out);
            model.Root.Visible = ferry.Leg != FerryLeg.Away &&
                (draws(at) || draws(at + bow * FerryPlan.Reach) || draws(at - bow * FerryPlan.HalfLength));
            if (!model.Root.Visible) continue;
            float tip = ferry.Id == Ferries.Shore ? seaLevel + .02f : PierSite.DeckHeight + .045f;
            model.Float(at, bow, seaLevel, still, Ferries.RampDown(ferry), tip);
        }
    }

    /// <summary>
    /// Where someone aboard a ferry, or on the part of their way on or off that crosses its deck and ramp, stands as
    /// drawn; null on the ground, the Pier or in the water.
    /// <paramref name="hop"/> is how far a hop between the ramp's tip and the water has gone, or below zero outside one.
    /// </summary>
    internal Vector3? Stand(World world, ITraveller t, out float hop) {
        hop = -1;
        if (t.Passage is not (Passage.Aboard or Passage.Boarding or Passage.GettingOff) || world.Ferries.Find(t.Ferry) is not FerryState ferry ||
            !shown.TryGetValue(ferry.Id, out var model)) return null;
        bool cart = t is TradeOrder;
        if (t.Passage == Passage.Aboard) return model.OnDeck(FerryWay.Place(cart, t.Spot));
        var landing = Ferries.LandingOf(ferry);
        var plan = FerryPlan.ToPlan(landing.Dock, landing.Bow, t.Pos);
        switch (FerryWay.Stretch(landing.AtPier, t.Passage == Passage.Boarding ? t.PassageStep - 1 : t.PassageStep)) {
            case FerryStretch.Deck: return plan.X > FerryPlan.HalfLength ? null : model.OnDeck(plan);
            case FerryStretch.Ramp: return model.OnRamp(plan);
            case FerryStretch.Hop:
                float share = Math.Clamp((plan.X - FerryPlan.Reach) / FerryLanding.Hop, 0, 1);
                var tip = model.OnRamp(FerryPlan.RampTip(plan.Y));
                var water = WorldView.StandsAt(t.Pos);
                float height = Mathf.Lerp(tip.Y, water.Y, share);
                if (cart) return water with { Y = height };
                hop = t.Passage == Passage.GettingOff ? share : 1 - share;
                return water with { Y = height + 4 * HopRise * share * (1 - share) };
            default: return null;
        }
    }
}
