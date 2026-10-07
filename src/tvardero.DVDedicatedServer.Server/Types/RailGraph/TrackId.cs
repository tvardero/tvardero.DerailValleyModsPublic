namespace tvardero.DVDedicatedServer.Server.Types;

/// <summary>Identifies a track segment in the rail graph.</summary>
/// <param name="Value">Underlying identifier.</param>
public record struct TrackId(ulong Value)
{
    private static ulong _counter;

    public static TrackId Zero { get; } = new(0);

    public static TrackId Next()
    {
        return new TrackId(++_counter);
    }
};