namespace tvardero.USSignals.Placement;

internal enum SignKind
{
    YardLimit,
    TrackEnd,
}

/// <summary>A sign to build.</summary>
/// <param name="Position">The foot of its post, at the height of the track.</param>
/// <param name="Facing">
/// Where its front looks, level and of length 1: back towards the train it is for.
/// </param>
/// <param name="Track">The track it stands at.</param>
/// <param name="Where">The station for a yard limit, the track for a track end.</param>
/// <param name="FromEnd">
/// For a track end, the middle of the track from the dead end back, so that it can be moved in front of what stands there.
/// </param>
internal sealed record PlannedSign(SignKind Kind, Point3 Position, Point3 Facing, int Track, string Where,
                                   IReadOnlyList<Point3>? FromEnd = null);

/// <param name="NoRoom">Places that should have a sign, but have no room for one.</param>
internal sealed record SignPlan(List<PlannedSign> Signs, int NoRoom);

/// <summary>
/// Decides where signs stand:
/// <list type="bullet">
/// <item>A yard limit sign on every line from the open line into a station with yards, beside the entry signal, or before
/// the first switch where there is none. It stands to the right of the train it is for, or to its left where another track
/// leaves no room.</item>
/// <item>A track end sign in the middle of the track, shortly before every dead end except those of turntable stalls.</item>
/// </list>
/// </summary>
internal sealed class SignPlanner
{
    // Where the signs stand. Distances are in metres, sideways ones from the middle of the track.

    /// <summary>A yard limit sign beside an entry signal stands this far out, past the signal.</summary>
    private const double BESIDE_SIGNAL = 3.8;

    /// <summary>A yard limit sign where there is no entry signal, or no room beside it.</summary>
    private const double YARD_LIMIT_OFFSET = 2.8;

    /// <summary>How far before the first switch a yard limit sign stands where there is no entry signal.</summary>
    private const double BEFORE_SWITCH = 30.0;

    /// <summary>How far back from there, or from the signal, to look for room.</summary>
    private const double YARD_LIMIT_SEARCH = 40.0;

    /// <summary>How far before the end a track end sign stands, where there is no buffer stop to stand in front of.</summary>
    private const double BEFORE_END = 0.5;

    /// <summary>How much of the track before a dead end is kept with its sign.</summary>
    private const double KEPT_FROM_END = 30.0;

    /// <summary>How near to any track a yard limit sign may stand, to stay clear of its cars.</summary>
    private const double YARD_LIMIT_CLEARANCE = 2.6;

    /// <summary>Two track ends this close are one piece of railway, even if the game does not connect them.</summary>
    private const double GAP = 2.0;

    private const double CELL = 8.0;

    private readonly TrackLayout _layout;
    private readonly SignalPlan _plan;
    private readonly Dictionary<(int X, int Z), List<Point3>> _grid = [];
    private readonly List<PlannedSign> _signs = [];
    private int _noRoom;

    private SignPlanner(TrackLayout layout, SignalPlan plan) => (_layout, _plan) = (layout, plan);

    public static SignPlan Plan(TrackLayout layout, SignalPlan plan)
    {
        var planner = new SignPlanner(layout, plan);
        planner.BuildGrid();
        planner.YardLimits();
        planner.TrackEnds();
        return new SignPlan(planner._signs, planner._noRoom);
    }

    private void YardLimits()
    {
        var withYards = new HashSet<string>(_plan.Map.Tracks.Where(t => t.Category is TrackCategory.Yard or TrackCategory.ExtraYard && t.Station != null)
                                                 .Select(t => t.Station!));
        var signals = _plan.Signals.ToDictionary(s => (s.Switch, s.Port));

        for (var s = 0; s < _layout.Switches.Count; s++)
        {
            var station = StationOf(s);
            if (station == null || !withYards.Contains(station)) continue;

            var ports = _layout.Switches[s].Ports;
            for (var p = 0; p < ports.Length; p++)
            {
                var (line, far) = Walk(ports[p].Track, ports[p].Start);
                // A line into the station is open line that leads somewhere else: not back into it, nor to a buffer.
                if (far == null || far == station || !line.Any(part => _plan.Map.Tracks[part.Track].OpenLine)) continue;

                var room = PastOpenSwitches(line);
                if (signals.TryGetValue((s, p), out var signal)) BesideSignal(signal, room, station);
                else BeforeSwitch(room, station);
            }
        }
    }

    private void BesideSignal(PlannedSignal signal, List<(int Track, bool Forward)> line, string station)
    {
        var distance = 0.0;
        foreach (var (track, point, _, walked) in Along(line))
        {
            if (track == signal.Track && point == signal.Point) distance = walked;
        }

        if (TryYardLimit(line, distance, distance, BESIDE_SIGNAL, station)) return;
        if (TryYardLimit(line, distance + 2.0, distance + YARD_LIMIT_SEARCH, YARD_LIMIT_OFFSET, station)) return;
        if (TryYardLimit(line, distance, distance + YARD_LIMIT_SEARCH, -YARD_LIMIT_OFFSET, station)) return;
        _noRoom++;
    }

    private void BeforeSwitch(List<(int Track, bool Forward)> line, string station)
    {
        const double TO = BEFORE_SWITCH + YARD_LIMIT_SEARCH;
        if (!TryYardLimit(line, BEFORE_SWITCH, TO, YARD_LIMIT_OFFSET, station)
            && !TryYardLimit(line, BEFORE_SWITCH, TO, -YARD_LIMIT_OFFSET, station)) _noRoom++;
    }

    /// <summary>The first place between two distances from the switch that is clear of all tracks.</summary>
    private bool TryYardLimit(List<(int Track, bool Forward)> line, double from, double to, double offset, string station)
    {
        foreach (var (track, point, forward, walked) in Along(line))
        {
            if (walked < from) continue;
            if (walked > to) break;
            // The train comes towards the switch, so the sign looks away from it.
            if (Beside(track, point, forward, offset) is not var (position, away) || !Clear(position, YARD_LIMIT_CLEARANCE)) continue;

            _signs.Add(new PlannedSign(SignKind.YardLimit, position, away, track, station));
            return true;
        }

        return false;
    }

    private void TrackEnds()
    {
        var tables = _layout.Tracks.Where(IsTurntable).Select(t =>
                            {
                                var (a, b) = (t.Points[0], t.Points[t.Points.Length - 1]);
                                var middle = new Point3((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
                                return (Middle: middle, Radius: Level(a, b) / 2);
                            })
                            .ToList();
        var ends = _layout.Tracks.SelectMany((t, i) => new[]
                          {
                              (Track: i, Start: true, At: t.Points[0]),
                              (Track: i, Start: false, At: t.Points[t.Points.Length - 1]),
                          })
                          .ToList();

        bool AtTurntable(Point3 p) => tables.Any(table => Level(table.Middle, p) <= table.Radius + GAP);

        foreach (var (track, start, at) in ends)
        {
            var current = _layout.Tracks[track];
            var connection = start ? current.Start : current.End;
            if (connection.Switch >= 0 || connection.Track >= 0 || IsTurntable(current)) continue;
            // An end at a turntable's pit leads onto its bridge.
            if (AtTurntable(at)) continue;
            if (ends.Any(other => other.Track != track && TrackLayout.Distance(other.At, at) < GAP)) continue;

            var line = Walk(track, start).Line;
            // A stall leads from a turntable into a roundhouse, or up to its wall.
            var (last, forward) = line[line.Count - 1];
            var points = _layout.Tracks[last].Points;
            if (AtTurntable(points[forward ? points.Length - 1 : 0])) continue;

            var fromEnd = Along(line).TakeWhile(step => step.Walked <= KEPT_FROM_END)
                                     .Select(step => _layout.Tracks[step.Track].Points[step.Point])
                                     .ToList();
            if (OnTrack(fromEnd, BEFORE_END) is not var (position, away)) continue;

            _signs.Add(new PlannedSign(SignKind.TrackEnd, position, away, track, current.Name, fromEnd));
        }
    }

    /// <summary>The place on the middle of a track this far from its end, and the way from there away from the end.</summary>
    /// <param name="fromEnd">Points of the track, from the end back. A distance beyond them gives the last place.</param>
    public static (Point3 Position, Point3 Away)? OnTrack(IReadOnlyList<Point3> fromEnd, double distance)
    {
        (Point3, Point3)? found = null;
        var walked = 0.0;

        for (var i = 1; i < fromEnd.Count; i++)
        {
            var (a, b) = (fromEnd[i - 1], fromEnd[i]);
            var level = Level(a, b);
            if (level < 1e-6) continue;

            var length = TrackLayout.Distance(a, b);
            var part = Math.Min(Math.Max((distance - walked) / length, 0.0), 1.0);
            found = (new Point3(a.X + (b.X - a.X) * part, a.Y + (b.Y - a.Y) * part, a.Z + (b.Z - a.Z) * part),
                     new Point3((b.X - a.X) / level, 0, (b.Z - a.Z) / level));

            walked += length;
            if (walked >= distance) break;
        }

        return found;
    }

    private static bool IsTurntable(Track track) => track.Name.Contains("Turntable Track");

    private static double Level(Point3 a, Point3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>
    /// The place <paramref name="offset" /> to the right of a train that comes along the track towards where
    /// <paramref name="awayIsForward" /> points away from, and the direction away.
    /// </summary>
    private (Point3 Position, Point3 Away)? Beside(int track, int point, bool awayIsForward, double offset)
    {
        var points = _layout.Tracks[track].Points;
        var before = points[Math.Max(point - 1, 0)];
        var after = points[Math.Min(point + 1, points.Length - 1)];
        var (x, z) = (after.X - before.X, after.Z - before.Z);
        if (!awayIsForward) (x, z) = (-x, -z);
        var size = Math.Sqrt(x * x + z * z);
        if (size < 1e-6) return null;

        var (ax, az) = (x / size, z / size);
        var p = points[point];
        return (new Point3(p.X - az * offset, p.Y, p.Z + ax * offset), new Point3(ax, 0, az));
    }

    private string? StationOf(int switchIndex) =>
        _layout.Switches[switchIndex].Ports.Select(p => _plan.Map.Tracks[p.Track])
               .FirstOrDefault(t => t.InStation && t.Station != null)
               ?.Station;

    /// <summary>The tracks from a switch to the next one, and the station of that one, or "" on the open line.</summary>
    private (List<(int Track, bool Forward)> Line, string? Far) Walk(int track, bool fromStart)
    {
        var line = new List<(int Track, bool Forward)>();
        var visited = new HashSet<int>();

        while (visited.Add(track))
        {
            line.Add((track, fromStart));
            var next = fromStart ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
            if (next.Switch >= 0) return (line, StationOf(next.Switch) ?? "");
            if (next.Track < 0) break;
            (track, fromStart) = (next.Track, next.TrackStart);
        }

        return (line, null);
    }

    /// <summary>
    /// The line followed straight on over the switches that are in no station, such as the crossovers of a double track, which
    /// can stand too close to the station to leave room for a sign before them.
    /// </summary>
    private List<(int Track, bool Forward)> PastOpenSwitches(List<(int Track, bool Forward)> line)
    {
        var whole = new List<(int Track, bool Forward)>(line);
        var passed = new HashSet<int>();

        while (true)
        {
            var (track, forward) = whole[whole.Count - 1];
            var next = forward ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
            if (next.Switch < 0 || StationOf(next.Switch) != null || !passed.Add(next.Switch)) return whole;

            var on = _layout.Switches[next.Switch];
            var (onward, start) = on.Ports[next.Port == 0 ? on.Through : 0];
            whole.AddRange(Walk(onward, start).Line);
        }
    }

    /// <summary>The points of these tracks in order, with how far along each is.</summary>
    private IEnumerable<(int Track, int Point, bool Forward, double Walked)> Along(List<(int Track, bool Forward)> line)
    {
        var walked = 0.0;
        Point3? previous = null;

        foreach (var (track, forward) in line)
        {
            var points = _layout.Tracks[track].Points;
            for (var n = 0; n < points.Length; n++)
            {
                var i = forward ? n : points.Length - 1 - n;
                if (previous is { } last) walked += TrackLayout.Distance(last, points[i]);
                previous = points[i];
                yield return (track, i, forward, walked);
            }
        }
    }

    private void BuildGrid()
    {
        foreach (var point in _layout.Tracks.SelectMany(t => t.Points))
        {
            var key = Cell(point);
            if (!_grid.TryGetValue(key, out var list)) _grid[key] = list = [];
            list.Add(point);
        }
    }

    private static (int X, int Z) Cell(Point3 p) => ((int)Math.Floor(p.X / CELL), (int)Math.Floor(p.Z / CELL));

    private bool Clear(Point3 p, double distance)
    {
        var (x, z) = Cell(p);
        for (var i = x - 1; i <= x + 1; i++)
        for (var j = z - 1; j <= z + 1; j++)
        {
            // Tracks on a bridge or in a tunnel underneath do not count.
            if (_grid.TryGetValue((i, j), out var list)
                && list.Any(other => Math.Abs(other.Y - p.Y) < 4.0 && Level(other, p) < distance)) return false;
        }

        return true;
    }
}
