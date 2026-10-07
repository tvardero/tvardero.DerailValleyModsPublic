using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

/// <summary>
/// Abstraction over rail graph edges - combines <see cref="Track"/>, <see cref="Junction"/>, <see cref="Turntable"/> and similar.
/// </summary>
[PublicAPI]
public interface IRailGraphEdge
{
    /// <summary>
    /// Checks if current graph segment is currently connected to another graph segment supplied by parameter <paramref name="other"/>.
    /// Some implementing types will never change their result for the same track (see <see cref="Track"/>),
    /// while some other might return different values at different times (see <see cref="Junction"/> or <see cref="Turntable"/>).
    /// </summary>
    /// <param name="other">Other graph segment.</param>
    /// <returns>
    /// True if this graph segment is currently connected to segment <paramref name="other"/>.
    /// False otherwise, or if <paramref name="other"/> is null.
    /// </returns>
    public bool IsCurrentlyConnectedTo(IRailGraphEdge? other);

    public IRailGraphEdge? TravelToNext(IRailGraphEdge? travelingFrom);
}
