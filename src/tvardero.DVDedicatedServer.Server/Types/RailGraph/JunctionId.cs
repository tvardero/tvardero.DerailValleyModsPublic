namespace tvardero.DVDedicatedServer.Server.Types;

public record struct JunctionId(string Value)
{
    public static JunctionId Empty { get; } = new(string.Empty);
}