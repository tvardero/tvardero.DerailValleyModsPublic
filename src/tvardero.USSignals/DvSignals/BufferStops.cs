using tvardero.USSignals.Placement;
using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>The game's buffer stops, its <c>BufferStop</c> components, as far as the world has them.</summary>
internal sealed class BufferStops
{
    /// <summary>How far from a dead end, along and across, a buffer stop can be and still be that end's.</summary>
    private const float ALONG = 15f;

    private const float ACROSS = 2f;

    /// <summary>Parts lower than this above the rails are not what a car runs into.</summary>
    private const float LOWEST = 0.5f;

    private const float HIGHEST = 3f;

    private readonly Component[] _stops;

    private BufferStops(Component[] stops) => _stops = stops;

    public int Count => _stops.Length;

    public static BufferStops Read() =>
        new(UnityEngine.Object.FindObjectsOfType(Reflect.Find("BufferStop")).Cast<Component>().ToArray());

    /// <summary>
    /// How far before the dead end the foremost part of its buffer stop is, negative if it is beyond the end, or null if there is
    /// no buffer stop.
    /// </summary>
    /// <param name="fromEnd">The middle of the track, from the dead end back.</param>
    public double? Front(IReadOnlyList<Point3> fromEnd)
    {
        if (SignPlanner.OnTrack(fromEnd, 0.0) is not var (at, towards)) return null;

        var end = new Vector3((float)at.X, (float)at.Y, (float)at.Z);
        var away = new Vector3((float)towards.X, 0f, (float)towards.Z);
        var across = new Vector3(away.z, 0f, -away.x);
        double? front = null;

        foreach (var stop in _stops)
        {
            var offset = stop.transform.position - end;
            if (Math.Abs(Vector3.Dot(offset, away)) > ALONG || Math.Abs(Vector3.Dot(offset, across)) > ACROSS
                || Math.Abs(offset.y) > HIGHEST) continue;

            foreach (var filter in stop.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                // Signals that hang on a buffer stop are not part of it.
                if (mesh == null || filter.GetComponentInParent<Signals.Common.SignalControllerDefinition>() != null) continue;

                var box = mesh.bounds;
                float back = float.MinValue, low = float.MaxValue, high = float.MinValue;
                float left = float.MaxValue, right = float.MinValue;
                for (var corner = 0; corner < 8; corner++)
                {
                    var local = box.center + Vector3.Scale(box.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    var p = filter.transform.TransformPoint(local) - end;
                    back = Math.Max(back, Vector3.Dot(p, away));
                    low = Math.Min(low, p.y);
                    high = Math.Max(high, p.y);
                    left = Math.Min(left, Vector3.Dot(p, across));
                    right = Math.Max(right, Vector3.Dot(p, across));
                }

                if (high < LOWEST || low > HIGHEST || left > ACROSS || right < -ACROSS || back > ALONG) continue;
                if (front == null || back > front) front = back;
            }
        }

        return front;
    }
}
