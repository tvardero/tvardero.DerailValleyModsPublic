using System.Collections;
using tvardero.USSignals.Placement;
using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>The game's railway as a <see cref="TrackLayout" />, with the game objects behind it.</summary>
internal sealed class WorldTracks
{
    public readonly TrackLayout Layout = new();

    /// <summary>The game's RailTrack for each track of the layout.</summary>
    public readonly List<object> Tracks = [];

    /// <summary>The game's sampled points of each track.</summary>
    public readonly List<Array> Points = [];

    /// <summary>The game's Junction for each switch of the layout.</summary>
    public readonly List<object> Junctions = [];

    private readonly Dictionary<object, int> _trackIndex = [];
    private readonly Dictionary<object, int> _junctionIndex = [];

    /// <summary>Reads every junction and every track.</summary>
    public static WorldTracks Read()
    {
        var world = new WorldTracks();

        foreach (var junction in (IEnumerable)Reflect.GetStatic(Reflect.Find("RailTrackRegistryBase"), "Junctions")!) world.AddJunction(junction);

        // The station map wants every track, also those that no junction leads to.
        // Unity finds them in no set order, and multiplayer needs the same signals with the same ids on every computer.
        var tracks = UnityEngine.Object.FindObjectsOfType(Reflect.Find("RailTrack"))
                                .Select(t => (Track: t, Points: t.Get("GetKinkedPointSet")?.Get("points") as Array))
                                .Where(t => t.Points is { Length: > 1 })
                                .OrderBy(t => t.Track.name, StringComparer.Ordinal)
                                .ThenBy(t => t.Points!.Length)
                                .ThenBy(t => Convert.ToDouble(t.Points!.GetValue(t.Points.Length - 1).Get("span")));
        foreach (var (track, _) in tracks) world.AddTrack(track);

        // Both lists grow while the tracks are followed.
        for (var i = 0; i < world.Tracks.Count; i++)
        {
            world.Connect(i, true);
            world.Connect(i, false);
        }

        return world;
    }

    private void AddJunction(object junction)
    {
        if (_junctionIndex.ContainsKey(junction)) return;

        var legs = ((IEnumerable)junction.Get("outBranches")!).Cast<object>().ToList();
        var ports = new List<object> { junction.Get("inBranch")! };
        ports.AddRange(legs);

        var added = new Switch(ports.Count);
        for (var port = 0; port < ports.Count; port++)
        {
            var track = ports[port].Get("track")!;
            added.Ports[port] = (AddTrack(track), (bool)ports[port].Get("first")!);
            if (port > 0 && Turnout.IsThrough(((Component)track).name)) added.Through = port;
        }

        added.Name = junction.Get("junctionData")!.Get("junctionIdLong") as string ?? "";
        _junctionIndex[junction] = Junctions.Count;
        Junctions.Add(junction);
        Layout.Switches.Add(added);
    }

    private int AddTrack(object track)
    {
        if (_trackIndex.TryGetValue(track, out var index)) return index;

        var points = (Array)track.Get("GetKinkedPointSet")!.Get("points")!;
        var positions = new Point3[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var position = points.GetValue(i).Get("position")!;
            positions[i] = new Point3(Convert.ToDouble(position.Get("x")), Convert.ToDouble(position.Get("y")),
                Convert.ToDouble(position.Get("z")));
        }

        _trackIndex[track] = index = Tracks.Count;
        Tracks.Add(track);
        Points.Add(points);
        var name = ((Component)track).name;
        Layout.Tracks.Add(new Track(name, positions) { Speed = TrackSpeed.Of(name, Curve(track)) });
        return index;
    }

    /// <summary>The bezier curve the game lays the track along.</summary>
    internal static List<CurvePoint> Curve(object track)
    {
        var curve = track.Get("curve")!;
        var item = curve.GetType().GetProperty("Item", Reflect.INSTANCE, null, null, [typeof(int)], null)!;
        var count = Convert.ToInt32(curve.Get("pointCount"));

        return Enumerable.Range(0, count)
                         .Select(i => item.GetValue(curve, [i]))
                         .Select(p => new CurvePoint(At(p, "position"), At(p, "globalHandle1"), At(p, "globalHandle2")))
                         .ToList();

        static Point3 At(object point, string name)
        {
            var at = (Vector3)point.Get(name)!;
            return new Point3(at.x, at.y, at.z);
        }
    }

    private void Connect(int index, bool start)
    {
        var track = Tracks[index];
        var junction = track.Get(start ? "inJunction" : "outJunction");
        var connection = Connection.DeadEnd;

        // Unity's destroyed or unset objects compare equal to null only as Unity objects.
        if (junction is UnityEngine.Object found && found != null)
        {
            AddJunction(junction);
            var at = _junctionIndex[junction];
            var port = Array.IndexOf(Layout.Switches[at].Ports, (index, start));
            if (port >= 0) connection = Connection.ToSwitch(at, port);
        }
        else if (track.Get(start ? "inBranch" : "outBranch") is { } branch
                 && branch.Get("track") is UnityEngine.Object next && next != null)
        {
            connection = Connection.ToTrack(AddTrack(next), (bool)branch.Get("first")!);
        }

        if (start) Layout.Tracks[index].Start = connection;
        else Layout.Tracks[index].End = connection;
    }
}
