using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Placement;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// Moves a track end sign in front of what stands at its dead end: once when it is built, and again when the player comes near,
/// as the world may not have all of it loaded before that.
/// </summary>
internal sealed class TrackEndSign : MonoBehaviour
{
    /// <summary>
    /// From the foremost thing on the track to the middle of the sign's post. The post's clamps reach 2.6 cm back from its
    /// middle, which leaves a gap of 6 cm.
    /// </summary>
    private const double BEFORE_BUFFER_STOP = 0.09;

    private const float NEAR = 150f;
    private const float INTERVAL = 2f;

    /// <summary>The middle of the track from the dead end back, as the track sees it, since the game moves the world.</summary>
    private Vector3[] _fromEnd = [];

    private string _track = "";
    private UnityModManager.ModEntry.ModLogger _logger = null!;
    private float _wakeAt;
    private bool _reported;

    /// <returns>Whether something was found to stand in front of.</returns>
    public bool Setup(IReadOnlyList<Point3> fromEnd, string track, BufferStops stops, UnityModManager.ModEntry.ModLogger logger)
    {
        _fromEnd = fromEnd.Select(p => transform.parent.InverseTransformPoint((float)p.X, (float)p.Y, (float)p.Z)).ToArray();
        _track = track;
        _logger = logger;
        return Place(stops, out _);
    }

    private void Update()
    {
        if (Time.unscaledTime < _wakeAt) return;
        _wakeAt = Time.unscaledTime + INTERVAL;

        var viewer = Camera.main;
        if (viewer == null || Vector3.Distance(viewer.transform.position, transform.position) > NEAR) return;

        try
        {
            var found = Place(BufferStops.Read(), out var what);
            if (found || !_reported) _logger.Log($"Track end sign on {_track}: {(found ? what : "nothing found to stand in front of")}.");
            _reported = true;
            if (found) enabled = false;
        }
        catch (Exception e)
        {
            _logger.LogException("Track end sign", e);
            enabled = false;
        }
    }

    private bool Place(BufferStops stops, out string what)
    {
        what = "";
        var points = _fromEnd.Select(local => transform.parent.TransformPoint(local))
                             .Select(p => new Point3(p.x, p.y, p.z))
                             .ToList();
        if (SignPlanner.OnTrack(points, 0.0) is not var (end, towards)
            || stops.Front(ToVector(end), ToVector(towards), out what) is not { } front
            || SignPlanner.OnTrack(points, front + BEFORE_BUFFER_STOP) is not var (position, away)) return false;

        what = $"{front:F2} m before the end, in front of {what}";
        transform.SetPositionAndRotation(ToVector(position), Quaternion.LookRotation(ToVector(away)));
        return true;
    }

    private static Vector3 ToVector(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
}
