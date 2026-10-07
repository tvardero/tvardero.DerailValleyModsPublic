using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

[PublicAPI]
public class Turntable : IRailGraphEdge
{
    private const float _PRECISION_DEGREES = 0.5f;

    public TurntableId Id { get; set; } = TurntableId.Zero;

    public float RotationDegrees
    {
        get;
        set => field = NormalizeDegrees(value);
    } = 0;

    public TurntableExit[] Exits { get; set; } = [];

    public bool IsTurntableDoubleSided { get; set; } = true;

    public float SnappingRangeDegrees { get; set; } = 5;

    public IRailGraphEdge? ConnectedTurntableEntry { get; private set; }

    public IRailGraphEdge? ConnectedTurntableExit { get; private set; }

    public bool AttemptSnap()
    {
        TurntableExit? entryMatch = FindMatchingExit(RotationDegrees);
        TurntableExit? exitMatch = IsTurntableDoubleSided ? FindMatchingExit(RotationDegrees + 180f) : null;

        if (entryMatch is null)
        {
            ConnectedTurntableEntry = null;
            ConnectedTurntableExit = null;
            return false;
        }

        ConnectedTurntableEntry = entryMatch.Value.Track;
        ConnectedTurntableExit = exitMatch?.Track;

        return true;
    }

    /// <inheritdoc />
    public bool IsCurrentlyConnectedTo(IRailGraphEdge? other)
    {
        if (other == null) return false;

        return other == ConnectedTurntableEntry || (IsTurntableDoubleSided && other == ConnectedTurntableExit);
    }

    /// <inheritdoc />
    public IRailGraphEdge? TravelToNext(IRailGraphEdge? travelingFrom)
    {
        if (travelingFrom == null) return null;

        if (travelingFrom == ConnectedTurntableEntry) return ConnectedTurntableExit;
        if (IsTurntableDoubleSided && travelingFrom == ConnectedTurntableExit) return ConnectedTurntableEntry;

        return null;
    }

    private static float NormalizeDegrees(float degrees)
    {
        degrees %= 360f;
        return degrees < 0f ? degrees + 360f : degrees;
    }

    private static float AngularDistanceDegrees(float a, float b)
    {
        float difference = Math.Abs(NormalizeDegrees(a) - NormalizeDegrees(b)) % 360f;
        return difference > 180f ? 360f - difference : difference;
    }

    private TurntableExit? FindMatchingExit(float rotationDegrees)
    {
        foreach (TurntableExit exit in Exits)
        {
            if (AngularDistanceDegrees(rotationDegrees, exit.Rotation) <= SnappingRangeDegrees) return exit;
        }

        return null;
    }

    public record struct TurntableExit(Track Track, float Rotation);
}
