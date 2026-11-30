namespace ChopChopMeow;

/// <summary>A burn each full second a lit torch stays in a crawl space.</summary>
internal struct CaveTorchHeat {
    public const int Hit = 5;
    private float seconds;

    public bool Tick(float step, bool exposed) {
        if (!exposed) { seconds = 0; return false; }
        seconds += step;
        if (seconds + .00001f < 1) return false;
        seconds -= 1;
        return true;
    }
}
