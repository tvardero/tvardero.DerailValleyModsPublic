using System.Text.RegularExpressions;

namespace tvardero.USSignals.Placement;

/// <summary>One signal to build. It governs trains that move towards the switch.</summary>
/// <param name="Port">The side of the switch: 0 for facing point moves, a leg for trailing moves.</param>
/// <param name="Track">The track the signal stands next to.</param>
/// <param name="Point">Index into that track's points.</param>
/// <param name="AwayIsForward">Whether going away from the switch means going towards the end of that track.</param>
/// <param name="Routes">2 if some route from here runs over the diverging leg of a switch.</param>
/// <param name="Governs">The name of the line or yard track whose trains the signal is for.</param>
/// <param name="Rule">Why there is a signal here.</param>
internal sealed record PlannedSignal(int Switch, int Port, int Track, int Point, bool AwayIsForward, bool Dwarf, int Routes,
                                     string Governs, string Rule);

/// <summary>A side of a switch that was considered and got no signal.</summary>
internal sealed record SkippedSignal(int Switch, int Port, string Governs, string Reason);

internal sealed record SignalPlan(List<PlannedSignal> Signals, List<SkippedSignal> Skipped)
{
    /// <summary>Places that should have a signal, but have no room for one.</summary>
    public int NoRoom => Skipped.Count(s => s.Reason == SignalPlanner.NO_ROOM);
}

/// <summary>
/// Decides where signals stand, the way a US railroad would:
/// <list type="bullet">
/// <item>Switches close to each other form one interlocking. Signals stand on the tracks that enter it, not inside it.</item>
/// <item>Every numbered yard track has a signal at each end a train can leave it by, before the first switch.</item>
/// <item>A yard or industry reached by a single lead has hand-thrown switches. Besides its tracks, only the lead is signalled.</item>
/// <item>The buffer end of a track gets no signal.</item>
/// <item>A signal stands to the right of its track, behind the point where it would foul the neighbouring one.</item>
/// <item>Running tracks get masts. Yard tracks, and places too tight for a mast, get dwarfs.</item>
/// </list>
/// </summary>
internal sealed class SignalPlanner
{
    public const double SIGNAL_OFFSET = 2.0;

    public const string NO_ROOM = "no room clear of the neighbouring tracks";

    private const double LEAD = 40.0;
    private const double RUNNING_STUB = 300.0;

    /// <summary>A part of the railway behind a single lead with at most this many switches is hand-thrown.</summary>
    private const int HAND_THROWN_SWITCHES = 8;

    private const double TRACK_CLEARANCE = 3.8;

    /// <summary>Some yard tracks are closer together than the usual clearance.</summary>
    private const double TIGHT_CLEARANCE = 3.2;
    private const double MAST_CLEARANCE = 2.3;
    private const double DWARF_CLEARANCE = 1.8;
    private const double CELL = 8.0;

    /// <summary>A yard track with a number, for example "[Y]_[HB]_[B-04-O]".</summary>
    private static readonly Regex NumberedTrack = new(@"^\[Y\]_\[\w+\]_\[\w+-\d+-\w+\]");

    private readonly TrackLayout _layout;
    private readonly double _trainLength;
    private readonly Dictionary<(int Switch, int Port), Link> _links = [];
    private readonly Dictionary<(int X, int Z), List<(int Track, int Point)>> _grid = [];
    private readonly HashSet<int> _handThrown = [];

    private SignalPlanner(TrackLayout layout, double trainLength) => (_layout, _trainLength) = (layout, trainLength);

    /// <param name="layout">The railway.</param>
    /// <param name="trainLength">Track between two switches shorter than this is part of the interlocking.</param>
    public static SignalPlan Plan(TrackLayout layout, double trainLength) => new SignalPlanner(layout, trainLength).Run();

    private SignalPlan Run()
    {
        BuildGrid();
        BuildLinks();
        FindHandThrown();

        var places = new List<(int Switch, int Port, string Rule)>();
        var skipped = new List<SkippedSignal>();
        foreach (var pair in _links)
        {
            var (needed, why) = Judge(pair.Key.Switch, pair.Value);
            if (needed) places.Add((pair.Key.Switch, pair.Key.Port, why));
            else skipped.Add(new SkippedSignal(pair.Key.Switch, pair.Key.Port, pair.Value.Governs, why));
        }

        places.Sort();
        var signalled = new HashSet<(int, int)>(places.Select(p => (p.Switch, p.Port)));
        var signals = new List<PlannedSignal>();

        foreach (var (switchIndex, port, rule) in places)
        {
            var link = _links[(switchIndex, port)];
            var mast = !link.Yard || IsThroughTrack(link);

            if (Stand(link, port, mast) is not { } spot)
            {
                skipped.Add(new SkippedSignal(switchIndex, port, link.Governs, NO_ROOM));
                continue;
            }

            var routes = HasDivergingRoute(switchIndex, port, signalled) ? 2 : 1;
            signals.Add(new PlannedSignal(switchIndex, port, spot.Track, spot.Point, spot.Forward, spot.Dwarf, routes, link.Governs, rule));
        }

        return new SignalPlan(signals, skipped);
    }

    private (bool Needed, string Why) Judge(int switchIndex, Link link)
    {
        // Every way out of a yard track, whatever the yard around it looks like.
        if (link.YardTrack != null) return (true, "yard track exit");

        if (_handThrown.Contains(switchIndex)) return (false, "switch inside a hand-thrown yard");

        if (link.To is not { } to)
        {
            return link.Running && link.Length >= RUNNING_STUB
                ? (true, "long dead end line")
                : (false, "dead end that is not a yard track");
        }

        if (_handThrown.Contains(to.Switch) && link.Length >= LEAD) return (true, "lead out of a hand-thrown yard");

        return link.Length >= _trainLength
            ? (true, "track between switches that holds a train")
            : (false, "track shorter than a train, part of an interlocking");
    }

    #region Topology

    private sealed class Link
    {
        public readonly List<(int Track, bool Forward)> Parts = [];
        public (int Switch, int Port)? To;
        public double Length;
        public string Name = "";

        /// <summary>The numbered yard track on the way, if there is one.</summary>
        public string? YardTrack;

        public string Governs => YardTrack ?? Name;

        public bool Yard => Name.StartsWith("[Y]");

        public bool Running => !Name.StartsWith("[");
    }

    private void BuildLinks()
    {
        for (var s = 0; s < _layout.Switches.Count; s++)
        {
            var ports = _layout.Switches[s].Ports;
            for (var p = 0; p < ports.Length; p++) _links[(s, p)] = Walk(ports[p].Track, ports[p].Start);
        }
    }

    /// <summary>Follows the track away from a switch until the next switch or the end of the line.</summary>
    private Link Walk(int track, bool fromStart)
    {
        var link = new Link();
        var visited = new HashSet<int>();
        var longest = -1.0;

        while (visited.Add(track))
        {
            var current = _layout.Tracks[track];
            link.Parts.Add((track, fromStart));

            var length = Length(current);
            link.Length += length;

            // The pieces inside a switch say nothing about what the track is.
            if (length > longest && !current.Name.StartsWith("[track"))
            {
                longest = length;
                link.Name = current.Name;
            }

            if (NumberedTrack.IsMatch(current.Name)) link.YardTrack ??= current.Name;

            var next = fromStart ? current.End : current.Start;
            if (next.Switch >= 0)
            {
                link.To = (next.Switch, next.Port);
                break;
            }

            if (next.Track < 0) break;
            (track, fromStart) = (next.Track, next.TrackStart);
        }

        return link;
    }

    private static double Length(Track track)
    {
        var length = 0.0;
        for (var i = 1; i < track.Points.Length; i++) length += Distance(track.Points[i - 1], track.Points[i]);
        return length;
    }

    /// <summary>Marks the switches that are only reached over one track, when there are few of them.</summary>
    private void FindHandThrown()
    {
        foreach (var pair in _links)
        {
            var (from, port) = pair.Key;
            if (pair.Value.To is not { } to) continue;

            var side = new HashSet<int> { to.Switch };
            var open = new Queue<int>(side);
            var bridge = from != to.Switch;

            while (bridge && open.Count > 0 && side.Count <= HAND_THROWN_SWITCHES)
            {
                var current = open.Dequeue();
                for (var p = 0; p < _layout.Switches[current].Ports.Length; p++)
                {
                    if (current == to.Switch && p == to.Port) continue;
                    if (_links[(current, p)].To is not { } next) continue;
                    if (next.Switch == from) bridge = false;
                    else if (side.Add(next.Switch)) open.Enqueue(next.Switch);
                }
            }

            if (bridge && side.Count <= HAND_THROWN_SWITCHES) _handThrown.UnionWith(side);
        }
    }

    /// <summary>Whether a yard track is the straight continuation of a running track at both ends.</summary>
    private bool IsThroughTrack(Link link)
    {
        if (link.To is not { } to) return false;

        var back = _links[to];
        if (back.To is not { } from) return false;

        return ReachesRunningTrack(from) && ReachesRunningTrack(to);
    }

    /// <summary>Goes straight on past the switch at this port, until a running track or a turn.</summary>
    private bool ReachesRunningTrack((int Switch, int Port) at)
    {
        for (var i = 0; i < 20; i++)
        {
            var through = _layout.Switches[at.Switch].Through;
            if (at.Port != 0 && at.Port != through) return false;

            var link = _links[(at.Switch, at.Port == 0 ? through : 0)];
            if (link.Running) return true;
            if (link.To is not { } next) return false;
            at = next;
        }

        return false;
    }

    private bool HasDivergingRoute(int switchIndex, int port, HashSet<(int, int)> signalled)
    {
        var open = new Stack<(int Switch, int Port)>();
        var visited = new HashSet<(int, int)>();
        open.Push((switchIndex, port));

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            var current = _layout.Switches[at.Switch];
            for (var exit = 0; exit < current.Ports.Length; exit++)
            {
                // Trains pass a switch between the single track and one leg.
                if ((at.Port == 0) == (exit == 0)) continue;

                var leg = at.Port == 0 ? exit : at.Port;
                if (leg != current.Through) return true;

                if (_links[(at.Switch, exit)].To is { } next && !signalled.Contains(next)) open.Push(next);
            }
        }

        return false;
    }

    #endregion

    #region Geometry

    private void BuildGrid()
    {
        for (var t = 0; t < _layout.Tracks.Count; t++)
        {
            var points = _layout.Tracks[t].Points;
            for (var i = 0; i < points.Length; i++)
            {
                var key = Cell(points[i]);
                if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = [];
                list.Add((t, i));
            }
        }
    }

    private static (int X, int Z) Cell(Point3 p) => ((int)Math.Floor(p.X / CELL), (int)Math.Floor(p.Z / CELL));

    private static double Distance(Point3 a, Point3 b)
    {
        var (x, y, z) = (a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        return Math.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>Whether any track other than the signal's own comes this close.</summary>
    private bool TrackWithin(Point3 p, double distance, HashSet<int> own)
    {
        var (x, z) = Cell(p);
        for (var i = x - 1; i <= x + 1; i++)
        for (var j = z - 1; j <= z + 1; j++)
        {
            if (!_grid.TryGetValue((i, j), out var list)) continue;

            foreach (var (track, point) in list)
            {
                if (own.Contains(track)) continue;

                var other = _layout.Tracks[track].Points[point];
                var (dx, dz) = (other.X - p.X, other.Z - p.Z);
                // Tracks on a bridge or in a tunnel underneath do not count.
                if (dx * dx + dz * dz < distance * distance && Math.Abs(other.Y - p.Y) < 4.0) return true;
            }
        }

        return false;
    }

    private readonly record struct Spot(int Track, int Point, bool Forward, bool Dwarf, double Distance);

    /// <summary>
    /// The first place next to the track, going away from the switch, that is clear of all other tracks. A mast that would have to
    /// stand much farther back than a dwarf is replaced by the dwarf.
    /// </summary>
    private Spot? Stand(Link link, int port, bool mast)
    {
        var dwarf = Find(link, port, TRACK_CLEARANCE, DWARF_CLEARANCE, true)
                    ?? Find(link, port, TIGHT_CLEARANCE, DWARF_CLEARANCE, true);
        if (!mast) return dwarf;

        var tall = Find(link, port, TRACK_CLEARANCE, MAST_CLEARANCE, false);
        if (tall == null) return dwarf;
        return dwarf != null && tall.Value.Distance > dwarf.Value.Distance + 30.0 ? dwarf : tall;
    }

    private Spot? Find(Link link, int port, double fouling, double clearance, bool dwarf)
    {
        // With a switch at both ends, a signal past the middle would belong to the other end.
        var limit = link.To == null ? link.Length : link.Length / 2.0;
        var first = port == 0 ? 12.0 : 8.0;
        var own = new HashSet<int>(link.Parts.Select(part => part.Track));
        var walked = 0.0;
        Point3? previous = null;

        foreach (var (track, forward) in link.Parts)
        {
            var points = _layout.Tracks[track].Points;
            for (var n = 0; n < points.Length; n++)
            {
                var i = forward ? n : points.Length - 1 - n;
                var p = points[i];
                if (previous is { } last) walked += Distance(last, p);
                previous = p;

                if (walked < first) continue;
                if (walked > Math.Min(first + 250.0, limit)) return null;

                var before = points[Math.Max(i - 1, 0)];
                var after = points[Math.Min(i + 1, points.Length - 1)];
                var (ax, az) = forward ? (after.X - before.X, after.Z - before.Z) : (before.X - after.X, before.Z - after.Z);
                var size = Math.Sqrt(ax * ax + az * az);
                if (size < 1e-6) continue;

                // The signal faces away from the switch, towards the train, and stands on the train's right.
                var signal = new Point3(p.X - az / size * SIGNAL_OFFSET, p.Y, p.Z + ax / size * SIGNAL_OFFSET);
                if (!TrackWithin(p, fouling, own) && !TrackWithin(signal, clearance, own))
                {
                    return new Spot(track, i, forward, dwarf, walked);
                }
            }
        }

        return null;
    }

    #endregion
}
