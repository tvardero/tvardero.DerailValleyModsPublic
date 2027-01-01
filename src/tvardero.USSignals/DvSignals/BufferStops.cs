using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>The game's buffer stops, its <c>BufferStop</c> components.</summary>
internal sealed class BufferStops
{
    /// <summary>
    /// From a buffer stop's origin to the front of its beam, towards the train. The PL Signals pack (MIT,
    /// github.com/Fuggschen/dv-PLSignals) hangs its signs on the stop this far along its forward axis.
    /// </summary>
    public const float BEAM_FRONT = 2.26f;

    /// <summary>How far from a dead end, along and across the track, the origin of its buffer stop can be.</summary>
    private const float ALONG = 6f;

    private const float ACROSS = 2f;
    private const float HEIGHT = 3f;

    private readonly Component[] _stops;

    private BufferStops(Component[] stops) => _stops = stops;

    public int Count => _stops.Length;

    /// <summary>Also those that are switched off, as the game does with what is far from the player.</summary>
    public static BufferStops Read() =>
        new(Resources.FindObjectsOfTypeAll(Reflect.Find("BufferStop"))
                     .Cast<Component>()
                     // Not the prefabs they are made from, which are in no scene.
                     .Where(stop => stop.gameObject.scene.IsValid())
                     .ToArray());

    /// <summary>
    /// How far before the dead end the front of its buffer stop's beam is, negative if it is beyond the end, or null if there
    /// is no buffer stop. <paramref name="what" /> says what was found, for the log.
    /// </summary>
    /// <param name="end">The middle of the track at the dead end.</param>
    /// <param name="away">Level and of length 1, from the end back along the track.</param>
    public double? Front(Vector3 end, Vector3 away, out string what)
    {
        var across = new Vector3(away.z, 0f, -away.x);
        var nearest = _stops.OrderBy(stop => (stop.transform.position - end).sqrMagnitude).FirstOrDefault();
        if (nearest == null)
        {
            what = "the world has no buffer stops";
            return null;
        }

        var offset = nearest.transform.position - end;
        var along = Vector3.Dot(offset, away);
        var side = Vector3.Dot(offset, across);
        var matches = Math.Abs(along) <= ALONG && Math.Abs(side) <= ACROSS && Math.Abs(offset.y) <= HEIGHT;

        // The way the stop itself faces is only logged: the track says where the train comes from.
        what = $"{(matches ? "buffer stop" : "no buffer stop here, the nearest is")} '{nearest.name}' "
               + $"{along:F2} m back, {side:F2} m aside, {offset.y:F2} m up, facing {Vector3.Dot(nearest.transform.forward, away):F2}";
        return matches ? along + BEAM_FRONT : null;
    }
}
