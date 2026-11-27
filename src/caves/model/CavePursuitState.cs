using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A den wolf hunting a player along connected cave passages.</summary>
public sealed class CavePursuitState {
    public int Den { get; set; }
    public CaveDenStage Stage { get; set; }
    public CaveLocation WolfAt { get; set; }
    public float StageAge { get; set; }
    public float Health { get; set; }
    public float Stagger { get; set; }
    public float KickTime { get; set; }
    public float BiteTime { get; set; }
    public float PullDistance { get; set; }
    public float WarningTime { get; set; }
    public int Kicks { get; set; }
    [JsonIgnore] public float KickProgress => KickTime > 0 ? KickTime / CaveDenEncounter.KickSeconds : -1;
    [JsonIgnore] public bool WolfVisible => Stage is not (CaveDenStage.Approach or CaveDenStage.Home);
    [JsonIgnore] public bool Immobilized => KickTime > 0 || Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;
    internal void Change(CaveDenStage next) { Stage = next; StageAge = 0; }

    internal bool Valid => (uint)Den < ValleyCaves.DenMouths.Length && Enum.IsDefined(Stage)
        && ValleyCaves.Layout.Contains(WolfAt) && float.IsFinite(StageAge) && StageAge >= 0 && float.IsFinite(Health)
        && float.IsFinite(Stagger) && float.IsFinite(KickTime) && float.IsFinite(BiteTime) && float.IsFinite(PullDistance)
        && float.IsFinite(WarningTime) && Kicks is >= 0 and <= 4;
}

public sealed partial class World {
    private const float CrawlBiteReach = 1.22f, KickReach = 1.48f, KickImpact = .18f;
    private static CaveLayout CaveGraph => ValleyCaves.Layout;
    public CavePursuitState? CavePursuit => S.Actor.CaveHunt;

    internal void KickCaveWolf() {
        if (CaveLocation == null || Downed || Forwarded(Verb.CaveKick) || CavePursuit is not { KickTime: 0 } wolf
            || wolf.Stage is not (CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull)
            || wolf.Stage == CaveDenStage.Pull && wolf.StageAge < 1) return;
        wolf.KickTime = .001f;
    }

    private void TickCaveWolf(float dt, CaveLocation player) {
        if (CavePursuit is not { } wolf) {
            for (int den = 0; den < ValleyCaves.DenMouths.Length; den++) {
                int node = ValleyCaves.DenMouths[den].Inside;
                if (CaveGraph.Range(player, node) == CaveDenRange.Outside) continue;
                S.Actor.CaveHunt = new CavePursuitState {
                    Den = den,
                    WolfAt = CaveGraph.AtNode(node),
                    Health = Data.WolfHealth,
                };
                break;
            }
            if (CavePursuit is not { } found) return;
            wolf = found;
        }
        wolf.StageAge += dt;
        int homeNode = ValleyCaves.DenMouths[wolf.Den].Inside;
        var home = CaveGraph.AtNode(homeNode);
        var place = ValleyCaves.Ground(CaveGraph.Position(wolf.WolfAt));
        float distance = CaveGraph.Distance(player, wolf.WolfAt);
        wolf.BiteTime = Math.Max(0, wolf.BiteTime - dt);
        if (wolf.KickTime > 0) {
            float before = wolf.KickTime;
            wolf.KickTime += dt;
            if (before < KickImpact && wolf.KickTime >= KickImpact && distance <= KickReach) {
                wolf.Kicks++;
                wolf.Health -= Data.WolfHealth / 5;
                Play("wolf_hit", place);
                wolf.Stagger = .4f;
                if (wolf.Kicks >= 4) { wolf.Change(CaveDenStage.Retreat); Say("The wolf retreats into its den."); } else if (wolf.Stage != CaveDenStage.Pull) wolf.Change(CaveDenStage.Chase);
                else wolf.BiteTime = Math.Max(.5f, wolf.BiteTime);
            }
            if (wolf.KickTime >= CaveDenEncounter.KickSeconds) wolf.KickTime = 0;
        }
        if (wolf.Stagger > 0) { wolf.Stagger = Math.Max(0, wolf.Stagger - dt); return; }
        bool crawling = CaveGraph.Height(player) == CaveHeight.Crawling;
        if (!crawling && wolf.Stage is CaveDenStage.Chase or CaveDenStage.Bite) wolf.Change(CaveDenStage.Standing);
        if (crawling && wolf.Stage == CaveDenStage.Standing) wolf.Change(CaveDenStage.Chase);
        switch (wolf.Stage) {
            case CaveDenStage.Approach:
                var range = CaveGraph.Range(player, homeNode);
                if (range == CaveDenRange.Outside) { S.Actor.CaveHunt = null; break; }
                if ((wolf.WarningTime -= dt) <= 0) { Play("wolf_growl_distance", place); wolf.WarningTime = 3; }
                if (range == CaveDenRange.Chase) {
                    wolf.Change(CaveDenStage.Chase);
                    Play("wolf_growl_approaching", place);
                }
                break;
            case CaveDenStage.Chase:
                Approach(2.5f, CrawlBiteReach);
                if (distance <= CrawlBiteReach + .04f && wolf.BiteTime == 0) wolf.Change(CaveDenStage.Bite);
                break;
            case CaveDenStage.Bite:
                if (wolf.StageAge < CaveDenEncounter.BiteSeconds) break;
                if (distance <= CrawlBiteReach + .20f) Hurt();
                if (Health < TakedownHealth) {
                    wolf.Change(CaveDenStage.Pull);
                    wolf.BiteTime = 1;
                    Play("tug_scream", Player);
                } else { wolf.Change(CaveDenStage.Chase); wolf.BiteTime = .72f; }
                break;
            case CaveDenStage.Pull:
                Pull(.67f);
                if (wolf.BiteTime <= 0) { Hurt(); wolf.BiteTime = 1; }
                if (Health <= Data.WolfBite || CaveGraph.Distance(player, homeNode) < .48f)
                    wolf.Change(CaveDenStage.DragIn);
                break;
            case CaveDenStage.DragIn:
                Pull(1.70f);
                if (CaveLocation is { } dragged && CaveGraph.Distance(dragged, homeNode) < .08f) {
                    wolf.Change(CaveDenStage.Feeding);
                    Play("wolf_bite", Player);
                    S.Mauled = true;
                    S.Health = 0;
                }
                break;
            case CaveDenStage.Standing:
                Approach(WolfHunt.RunSpeed, .92f);
                if (distance <= 1.06f && wolf.BiteTime <= 0) { Hurt(limited: false); wolf.BiteTime = .97f; }
                break;
            case CaveDenStage.Retreat:
                wolf.WolfAt = CaveGraph.Towards(wolf.WolfAt, home, dt * 2.18f);
                if (CaveGraph.Distance(wolf.WolfAt, homeNode) <= .001f) wolf.Change(CaveDenStage.Home);
                break;
            case CaveDenStage.Home:
                if (CaveGraph.Range(player, homeNode) == CaveDenRange.Outside) S.Actor.CaveHunt = null;
                break;
        }

        void Approach(float speed, float reach) =>
            wolf.WolfAt = CaveGraph.Towards(wolf.WolfAt, player, Math.Clamp(distance - reach, 0, speed * dt));

        void Pull(float pace) {
            var next = CaveGraph.Towards(player, home, dt * pace);
            wolf.PullDistance += CaveGraph.Distance(player, next);
            wolf.WolfAt = CaveGraph.Towards(next, home, CrawlBiteReach);
            var head = Player - ValleyCaves.Ground(CaveGraph.Position(next));
            SetCavePosition(next, head);
            S.Actor.Warp++;
        }

        void Hurt(bool limited = true) {
            S.Health = Math.Max(limited ? 1 : 0, Health - Data.WolfBite);
            Play("wolf_bite", Player);
        }
    }

    internal void HitStandingCaveWolf(Swing swing, WeaponSwing? weapon, float elapsed) {
        if (CaveLocation is not { } at || S.Actor.CaveSwingHit || CavePursuit is not { Stage: CaveDenStage.Standing } wolf
            || CaveGraph.Distance(at, wolf.WolfAt) > 2) return;
        var position = ValleyCaves.Ground(CaveGraph.Position(wolf.WolfAt));
        var body = new Wolf { Pos = position, SnapTo = Player };
        bool lands = weapon == null ? Swings.Touches(Swings.Shape(swing.Action), Player, swing.Aim, body)
            : weapon.TouchesDuring(Player, swing.Aim, body, swing.Elapsed, elapsed);
        if (!lands) return;
        S.Actor.CaveSwingHit = true;
        wolf.Health -= swing.Damage;
        wolf.Stagger = .4f;
        Play(weapon?.IsBucket == true ? "bucket_hit" : "wolf_hit", position);
        if (wolf.Health <= 0) wolf.Change(CaveDenStage.Home);
        else if (swing.Action == ActorAction.TorchSwing) wolf.Change(CaveDenStage.Retreat);
    }
}
