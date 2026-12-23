using Godot;

namespace ChopChopMeow;

/// <summary>Where the builder stands and faces, in the same local coordinates as the assembly and its parts.</summary>
internal readonly record struct WorkshopRoute(Vector2 Stand, float Yaw, float Walked, float Walking) {
    internal const float Fitted = .73f, Push = .45f;
    private const float Right = Mathf.Pi / 2;
    internal static Vector3 Shelf(int slot) => new(-3.13f + slot % 2 * .39f, WorkshopSite.ShelfTop + .008f, -2.49f + slot / 2 * .56f);

    internal static WorkshopRoute At(WorkshopWork work, WorkshopProject project) {
        float p = work.Progress;
        var start = project.WorkStand;
        if (work.Step == project.Steps.Length) return Checkout(project, p);
        if (work.ComponentSlot is not int slot) return new(start, Right, 0, 0);
        var pick = new Vector2(-2.20f, Shelf(slot).Z);
        float outwards = Travel(.025f, .22f, p), back = Travel(.42f, .62f, p);
        float angle = Mathf.Atan2(start.X - pick.X, start.Y - pick.Y);
        float yaw = Right + (Right + angle) * Mathf.SmoothStep(0, .06f, p) + (Right - angle) * Mathf.SmoothStep(.18f, .255f, p)
            + (Right + angle) * Mathf.SmoothStep(.38f, .45f, p) + (Right - angle) * Mathf.SmoothStep(.58f, .65f, p);
        return new(start.Lerp(pick, outwards - back), yaw, start.DistanceTo(pick) * (outwards + back),
            Stride(.025f, .22f, p) + Stride(.42f, .62f, p));
    }

    private static WorkshopRoute Checkout(WorkshopProject project, float p) {
        var start = project.WorkStand;
        var corner = new Vector2(start.X, project.PushAt.Z - .48f);
        var rear = new Vector2(project.PushAt.X, corner.Y);
        float along = Travel(.02f, .24f, p), across = Travel(.24f, .4f, p);
        float push = PushDistance(p);
        var at = start.Lerp(corner, along).Lerp(rear, across) + Vector2.Down * push;
        float yaw = Right * (1 + Mathf.SmoothStep(0, .05f, p) - Mathf.SmoothStep(.21f, .27f, p) - Mathf.SmoothStep(.37f, .42f, p));
        return new(at, yaw, start.DistanceTo(corner) * along + corner.DistanceTo(rear) * across + push,
            Stride(.02f, .4f, p) + Stride(Push, 1, p));
    }

    internal static float PushDistance(float p) => WorkshopSite.CheckoutDepth * Travel(Push, 1, p);

    // A short ease at either end leaves the middle of a walk at a steady pace.
    private static float Travel(float from, float to, float p) {
        float t = Mathf.Clamp((p - from) / (to - from), 0, 1);
        return (t < .1f ? 5 * t * t : t > .9f ? .9f - 5 * (1 - t) * (1 - t) : t - .05f) / .9f;
    }

    private static float Stride(float from, float to, float p) =>
        Mathf.SmoothStep(from, from + .02f, p) * (1 - Mathf.SmoothStep(to - .02f, to, p));
}
