namespace tvardero.DVDedicatedServer.Server.Types;

public record struct TurntableId(int Value)
{
    public static TurntableId Zero { get; } = new(0);
}
