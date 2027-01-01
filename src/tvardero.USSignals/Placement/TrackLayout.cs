namespace tvardero.USSignals.Placement;

internal readonly record struct Point3(double X, double Y, double Z);

/// <summary>What one end of a track connects to: a port of a switch, the end of another track, or nothing.</summary>
internal readonly record struct Connection(int Switch, int Port, int Track, bool TrackStart)
{
    public static readonly Connection DeadEnd = new(-1, -1, -1, false);

    public static Connection ToSwitch(int switchIndex, int port) => new(switchIndex, port, -1, false);

    public static Connection ToTrack(int track, bool start) => new(-1, -1, track, start);
}

internal sealed class Track(string name, Point3[] points)
{
    public readonly string Name = name;

    /// <summary>Densely sampled centre line, from the start of the track to its end.</summary>
    public readonly Point3[] Points = points;

    /// <summary>The highest posted speed along it, in km/h, see <see cref="TrackSpeed" />.</summary>
    public int Speed;

    public Connection Start = Connection.DeadEnd;
    public Connection End = Connection.DeadEnd;
}

/// <summary>One switch. Port 0 is the single track in front of the points, the other ports are its legs.</summary>
internal sealed class Switch(int ports)
{
    /// <summary>The game's junction id, only used to tell the switches apart in a dump.</summary>
    public string Name = "";

    public readonly (int Track, bool Start)[] Ports = new (int, bool)[ports];

    /// <summary>The port of the straight leg.</summary>
    public int Through = 1;
}

internal sealed class TrackLayout
{
    public readonly List<Track> Tracks = [];
    public readonly List<Switch> Switches = [];

    public static double Distance(Point3 a, Point3 b)
    {
        var (x, y, z) = (a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        return Math.Sqrt(x * x + y * y + z * z);
    }

    public static double Length(Track track)
    {
        var length = 0.0;
        for (var i = 1; i < track.Points.Length; i++) length += Distance(track.Points[i - 1], track.Points[i]);
        return length;
    }
}
