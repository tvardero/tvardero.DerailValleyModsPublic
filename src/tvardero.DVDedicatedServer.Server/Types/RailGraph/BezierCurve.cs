using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

[PublicAPI]
public class BezierCurve
{
    public static BezierCurve Empty { get; } = new();
}