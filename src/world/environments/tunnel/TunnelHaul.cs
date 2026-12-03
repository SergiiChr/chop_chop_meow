namespace ChopChopMeow;

/// <summary>Brings the tunnel's lining materials from storage. Water comes through the steel pipes.</summary>
internal sealed class TunnelHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker w, Thing site, ref Carry best) {
        foreach (var (item, wanted) in TunnelProject.Materials) {
            if (item == Water.Liquid) continue;
            int need = world.Tunnel.Need(site, item);
            if (need > 0 && world.SourceFor(item, w.Pos, site.Id) is Thing source)
                Offer(ref best, Bring(site, source, item, need, wanted - need, wanted));
        }
    }

    public override string Wait(Thing site) => world.Tunnel.Stage == TunnelStage.SupplyMaterials
        ? "Waiting for lining materials in storage" : "The tunnel needs no deliveries now";
}
