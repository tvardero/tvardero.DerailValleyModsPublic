using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

[PublicAPI]
public class RailGraph
{
    public List<Track> Tracks { get; set; } = [];

    public List<Junction> Junctions { get; set; } = [];

    public List<Turntable> Turntables { get; set; } = [];
}
