using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// The game's buffer stops, its <c>BufferStop</c> components. DV Signals hangs its buffer stop signals on them, and the PL
/// Signals pack its track end sign, so their transforms say where the beam is: at the track's middle, with the forward axis
/// towards the train, and the beam's front a fixed way along it.
/// </summary>
internal sealed class BufferStops
{
    /// <summary>
    /// From a buffer stop's origin to the front of its beam, along its forward axis. Taken from where the PL Signals pack (MIT,
    /// github.com/Fuggschen/dv-PLSignals) stands its Z1 sign against the beam.
    /// </summary>
    private static readonly Vector3 BeamFront = new(0f, 0f, 2.26f);

    /// <summary>How far from a dead end the origin of its buffer stop can be.</summary>
    private const float REACH = 5f;

    private readonly Component[] _stops;

    private BufferStops(Component[] stops) => _stops = stops;

    public int Count => _stops.Length;

    public static BufferStops Read() =>
        new(UnityEngine.Object.FindObjectsOfType(Reflect.Find("BufferStop")).Cast<Component>().ToArray());

    /// <summary>
    /// How far before the dead end the front of its buffer stop's beam is, negative if it is beyond the end, or null if there
    /// is no buffer stop.
    /// </summary>
    /// <param name="end">The middle of the track at the dead end.</param>
    /// <param name="away">Level and of length 1, from the end back along the track.</param>
    public double? Front(Vector3 end, Vector3 away)
    {
        var nearest = _stops.Where(stop => Vector3.Dot(stop.transform.forward, away) > 0.7f)
                            .OrderBy(stop => (stop.transform.position - end).sqrMagnitude)
                            .FirstOrDefault();

        if (nearest == null || Vector3.Distance(nearest.transform.position, end) > REACH) return null;

        return Vector3.Dot(nearest.transform.TransformPoint(BeamFront) - end, away);
    }
}
