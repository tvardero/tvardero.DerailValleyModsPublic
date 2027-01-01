using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>Looks with raycasts whether a signal stands in a tunnel.</summary>
internal static class TunnelProbe
{
    // Above any train, so that cars are never taken for a ceiling.
    private const float CEILING_FROM = 4.7f;
    private const float CEILING_REACH = 10f;
    private const float CEILING_SPREAD = 3f; // along the track, on both sides of the signal
    private const float WALL_HEIGHT = 2.5f;
    private const float WALL_REACH = 8f;

    private static readonly RaycastHit[] Hits = new RaycastHit[32];

    /// <param name="track">The middle of the track beside the signal.</param>
    /// <param name="along">Level direction of the track.</param>
    /// <param name="aside">Level direction from the track to the signal.</param>
    /// <returns>Whether there is rock above and on both sides, and how far from the middle of the track the signal's wall is.</returns>
    public static bool Check(Vector3 track, Vector3 along, Vector3 aside, out float wall, out string found)
    {
        wall = 0f;
        found = "";

        for (var i = -1; i <= 1; i++)
        {
            var from = track + Vector3.up * CEILING_FROM + along * (i * CEILING_SPREAD);
            if (Nearest(from, Vector3.up, CEILING_REACH) is not { } ceiling) return false;
            if (i == 0) found = $"ceiling {ceiling.collider.name}";
        }

        var height = track + Vector3.up * WALL_HEIGHT;
        var near = Nearest(height, aside, WALL_REACH);
        var far = Nearest(height, -aside, WALL_REACH);
        found += $", walls {near?.collider.name ?? "none"} and {far?.collider.name ?? "none"}";
        if (near is not { } hit || far == null) return false;

        wall = hit.distance;
        return true;
    }

    /// <summary>How far the rock or anything else solid is in a direction.</summary>
    public static float? Distance(Vector3 from, Vector3 direction, float reach) => Nearest(from, direction, reach)?.distance;

    /// <summary>The nearest solid part of the world. Vehicles and loose things have a rigid body, and the player a controller.</summary>
    private static RaycastHit? Nearest(Vector3 from, Vector3 direction, float reach)
    {
        var count = Physics.RaycastNonAlloc(from, direction, Hits, reach, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        RaycastHit? nearest = null;
        for (var i = 0; i < count; i++)
        {
            var hit = Hits[i];
            if (hit.collider.attachedRigidbody != null || hit.collider is CharacterController) continue;
            if (nearest is not { } best || hit.distance < best.distance) nearest = hit;
        }

        return nearest;
    }
}
