using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

[PublicAPI]
public class Track : IRailGraphEdge
{
    public TrackId Id { get; set; } = TrackId.Zero;

    public string Name { get; set; } = string.Empty;

    public BezierCurve Curve { get; set; } = BezierCurve.Empty;

    public IRailGraphEdge? Next { get; set; }

    public IRailGraphEdge? Prev { get; set; }

    /// <inheritdoc />
    public bool IsCurrentlyConnectedTo(IRailGraphEdge? other)
    {
        if (other == null) return false;

        return other == Next || other == Prev;
    }

    /// <inheritdoc />
    public IRailGraphEdge? TravelToNext(IRailGraphEdge? travelingFrom)
    {
        if (travelingFrom == null) return null;

        if (travelingFrom == Prev) return Next;
        if (travelingFrom == Next) return Prev;

        return null;
    }
}
