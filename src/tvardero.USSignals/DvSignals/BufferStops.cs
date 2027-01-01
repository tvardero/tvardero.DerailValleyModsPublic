using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// Finds what a car runs into at a dead end. Where the game's buffer stops keep their shape is not known, so this looks both for
/// anything solid on the track and for the parts of its <c>BufferStop</c> components.
/// </summary>
internal sealed class BufferStops
{
    /// <summary>How far before a dead end its buffer stop can be.</summary>
    private const float ALONG = 10f;

    /// <summary>A part belongs to this track if it reaches this close to its middle.</summary>
    private const float ACROSS = 1f;

    /// <summary>The heights over the rails at which a car would hit a buffer stop.</summary>
    private static readonly float[] Heights = [0.8f, 1f, 1.2f];

    private static readonly float[] Sides = [-0.6f, 0f, 0.6f];

    private readonly Component[] _stops;

    private BufferStops(Component[] stops) => _stops = stops;

    public int Count => _stops.Length;

    public static BufferStops Read() =>
        new(UnityEngine.Object.FindObjectsOfType(Reflect.Find("BufferStop")).Cast<Component>().ToArray());

    /// <summary>
    /// How far before the dead end the foremost thing on the track is, negative if it is beyond the end, or null if there is
    /// nothing. <paramref name="what" /> names it for the log.
    /// </summary>
    /// <param name="end">The middle of the track at the dead end.</param>
    /// <param name="away">Level and of length 1, from the end back along the track.</param>
    public double? Front(Vector3 end, Vector3 away, out string what)
    {
        var across = new Vector3(away.z, 0f, -away.x);
        var front = float.MinValue;
        var found = "";

        // Anything solid that a car coming along the track would hit.
        foreach (var height in Heights)
        foreach (var side in Sides)
        {
            var from = end + away * ALONG + across * side + Vector3.up * height;
            foreach (var hit in Physics.RaycastAll(from, -away, ALONG + 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                var back = ALONG - hit.distance;
                if (back <= front || IsRollingStockOrPlayer(hit.collider.transform)) continue;
                (front, found) = (back, $"collider {Path(hit.collider.transform)}");
            }
        }

        // The buffer stop's looks, in case it has no collider there. World bounds stay right for meshes the game has batched.
        foreach (var stop in _stops)
        {
            if (Vector3.Distance(stop.transform.position, end) > ALONG * 2f) continue;

            foreach (var renderer in stop.GetComponentsInChildren<Renderer>())
            {
                // Signals that hang on a buffer stop are not part of it.
                if (renderer.GetComponentInParent<Signals.Common.SignalControllerDefinition>() != null) continue;

                var box = renderer.bounds;
                var offset = box.center - end;
                var along = Vector3.Dot(offset, away);
                var reach = Math.Abs(box.extents.x * away.x) + Math.Abs(box.extents.z * away.z);
                var width = Math.Abs(box.extents.x * across.x) + Math.Abs(box.extents.z * across.z);
                var back = along + reach;

                if (box.max.y - end.y < Heights[0] - 0.3f || box.min.y - end.y > Heights[Heights.Length - 1]) continue;
                if (Math.Abs(Vector3.Dot(offset, across)) - width > ACROSS || back > ALONG || back < -1f || back <= front) continue;
                (front, found) = (back, $"buffer stop part {Path(renderer.transform)}");
            }
        }

        what = found;
        return front == float.MinValue ? null : front;
    }

    private static bool IsRollingStockOrPlayer(Transform at)
    {
        for (var t = at; t != null; t = t.parent)
            if (t.GetComponent("TrainCar") != null || t.GetComponent("CharacterController") != null) return true;

        return false;
    }

    private static string Path(Transform at)
    {
        var path = at.name;
        for (var t = at.parent; t != null; t = t.parent) path = $"{t.name}/{path}";
        return path;
    }
}
