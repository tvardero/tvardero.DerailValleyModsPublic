using System.Globalization;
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
                                     string Governs, string Rule, string KindReason, bool LastResort);

/// <summary>A side of a switch that was considered and got no signal.</summary>
internal sealed record SkippedSignal(int Switch, int Port, string Governs, string Reason);

internal sealed record SignalPlan(List<PlannedSignal> Signals, List<SkippedSignal> Skipped, StationMap Map)
{
    /// <summary>Places that should have a signal, but have no room for one.</summary>
    public int NoRoom => Skipped.Count(s => s.Reason == SignalPlanner.NO_ROOM);
}

/// <summary>
/// Decides where signals stand, the way a US railroad would:
/// <list type="bullet">
/// <item>Switches close to each other form one interlocking. Signals stand on the tracks that enter it, not inside it.</item>
/// <item>Numbered yard tracks that join into one lead share a signal on it. Where a ladder runs straight into the mainline, and
/// in yards that trains depart from, each track has its own.</item>
/// <item>A yard's through track and a long road through a station are signalled at both ends.</item>
/// <item>A service area has a signal where it is left, and none inside.</item>
/// <item>A spur has no signals, not even at its exit, and neither has abandoned track.</item>
/// <item>The buffer end of a track gets no signal.</item>
/// <item>A signal stands to the right of its track, behind the point where it would foul the neighbouring one.</item>
/// <item>The mainline, through tracks and run tracks have masts, everything else dwarfs.</item>
/// </list>
/// </summary>
internal sealed class SignalPlanner
{
    public const double SIGNAL_OFFSET = 2.0;

    public const string NO_ROOM = "no room clear of the neighbouring tracks";

    /// <summary>A lead shorter than this cannot serve all the tracks behind it with one signal.</summary>
    private const double LEAD_ROOM = 40.0;

    /// <summary>The same for the lead out of a yard: the one of Harbor's C yard is 35 m.</summary>
    private const double YARD_LEAD_ROOM = 34.0;

    /// <summary>
    /// The same for yards with passenger platforms, and yards with outbound tracks that run through to the mainline. Trains depart
    /// from those, so only a long lead takes the signals off the tracks.
    /// </summary>
    private const double DEPARTURE_LEAD_ROOM = 250.0;

    /// <summary>A "--" track shorter than this is a piece of a ladder, not a through track.</summary>
    private const double THROUGH_LENGTH = 100.0;

    /// <summary>A road through a station at least this long between two switches is a run track, signalled at both ends.</summary>
    private const double RUN_TRACK_LENGTH = 300.0;

    /// <summary>Where this many numbered tracks join, their lead takes the signal even if it is a mainline through the station.</summary>
    private const int SHARED_LEAD_TRACKS = 4;

    private const string RUN_TRACK = "run track through a station";

    /// <summary>A part of the railway behind a single lead with at most this many switches is hand-thrown.</summary>
    private const int HAND_THROWN_SWITCHES = 8;

    private const double TRACK_CLEARANCE = 3.8;

    /// <summary>Some yard tracks are closer together than the usual clearance.</summary>
    private const double TIGHT_CLEARANCE = 3.2;

    /// <summary>The last resort for a dwarf between the closest yard tracks.</summary>
    private const double SQUEEZED_CLEARANCE = 2.9;
    private const double MAST_CLEARANCE = 2.3;
    private const double DWARF_CLEARANCE = 1.8;
    private const double CELL = 8.0;

    /// <summary>A yard track with a number, for example "[Y]_[HB]_[B-04-O]".</summary>
    private static readonly Regex NumberedTrack = new(@"^\[Y\]_\[(?<yard>\w+\]_\[\w+)-\d+-(?<use>\w+)\]");

    /// <summary>How far from its track the place of a rural platform may be.</summary>
    private const double PLATFORM_REACH = 15.0;

    /// <summary>A track id of the game, such as "HB-F1LP" for "[Y]_[HB]_[F-01-LP]".</summary>
    private static readonly Regex TrackId = new(@"^(?<station>\w+)-(?<yard>[A-Z])(?<number>\d+)(?<use>[A-Z]+)$");

    private readonly TrackLayout _layout;
    private readonly double _trainLength;

    /// <summary>Passenger platform tracks besides those named "-LP".</summary>
    private readonly HashSet<int> _platforms = [];
    private readonly Dictionary<(int Switch, int Port), Link> _links = [];
    private readonly Dictionary<(int X, int Z), List<(int Track, int Point)>> _grid = [];
    private readonly HashSet<int> _handThrown = [];

    /// <summary>The signals that trains leaving a passenger platform come to first, which are masts.</summary>
    private readonly HashSet<(int Switch, int Port)> _platformExits = [];
    private StationMap _map = null!;

    private SignalPlanner(TrackLayout layout, double trainLength) => (_layout, _trainLength) = (layout, trainLength);

    /// <param name="layout">The railway.</param>
    /// <param name="trainLength">Track between two switches shorter than this is part of the interlocking.</param>
    /// <param name="platforms">
    /// Further passenger platforms, separated by ";": track ids such as "HB-F1LP", or places "x,y,z" next to a track.
    /// </param>
    public static SignalPlan Plan(TrackLayout layout, double trainLength, string platforms = "")
    {
        var planner = new SignalPlanner(layout, trainLength);
        planner.FindPlatforms(platforms);
        return planner.Run();
    }

    private void FindPlatforms(string platforms)
    {
        foreach (var platform in platforms.Split([';'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (TrackId.Match(platform) is { Success: true } id)
            {
                var name = $"[Y]_[{id.Groups["station"]}]_[{id.Groups["yard"]}-{int.Parse(id.Groups["number"].Value):00}-{id.Groups["use"]}]";
                for (var t = 0; t < _layout.Tracks.Count; t++)
                    if (_layout.Tracks[t].Name == name) _platforms.Add(t);
                continue;
            }

            var xyz = platform.Split(',');
            if (xyz.Length != 3) continue;
            var at = new Point3(Number(xyz[0]), Number(xyz[1]), Number(xyz[2]));

            var nearest = -1;
            var distance = PLATFORM_REACH;
            for (var t = 0; t < _layout.Tracks.Count; t++)
            foreach (var point in _layout.Tracks[t].Points)
            {
                if (TrackLayout.Distance(point, at) is var d && d < distance) (nearest, distance) = (t, d);
            }

            if (nearest >= 0) _platforms.Add(nearest);
        }

        static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
    }

    private bool IsPlatform(int track) =>
        _platforms.Contains(track) || NumberedTrack.Match(_layout.Tracks[track].Name) is { Success: true } m && m.Groups["use"].Value == "LP";

    private SignalPlan Run()
    {
        _map = StationMap.Build(_layout);
        BuildGrid();
        BuildLinks();
        FindHandThrown();

        var places = new List<(int Switch, int Port, string Rule)>();
        var skipped = new List<SkippedSignal>();
        var exits = Exits();
        foreach (var pair in _links)
        {
            var (needed, why) = exits.TryGetValue(pair.Key, out var exit) ? (true, exit) : Judge(pair.Key.Switch, pair.Value);
            if (needed) places.Add((pair.Key.Switch, pair.Key.Port, why));
            else skipped.Add(new SkippedSignal(pair.Key.Switch, pair.Key.Port, pair.Value.Governs, why));
        }

        places.Sort();
        var signalled = new HashSet<(int, int)>(places.Select(p => (p.Switch, p.Port)));
        var signals = new List<PlannedSignal>();

        foreach (var (switchIndex, port, rule) in places)
        {
            var link = _links[(switchIndex, port)];
            var platform = _platformExits.Contains((switchIndex, port)) || link.Parts.Any(part => IsPlatform(part.Track));
            if (Stand(link, port, rule == RUN_TRACK, platform) is not { } spot)
            {
                skipped.Add(new SkippedSignal(switchIndex, port, link.Governs, NO_ROOM));
                continue;
            }

            var routes = HasDivergingRoute(switchIndex, port, signalled) ? 2 : 1;
            signals.Add(new PlannedSignal(switchIndex, port, spot.Track, spot.Point, spot.Forward, spot.Dwarf, routes, link.Governs, rule, spot.Reason, spot.LastResort));
        }

        return new SignalPlan(signals, skipped, _map);
    }

    /// <summary>
    /// Where trains leave the numbered yard tracks and the service areas. Tracks that join into one lead with room for a signal
    /// share the signal on it. Without such a lead, as where a ladder runs straight into the mainline, each track has its own.
    /// </summary>
    private Dictionary<(int Switch, int Port), string> Exits()
    {
        var exits = new Dictionary<(int Switch, int Port), string>();
        var departures = new HashSet<string>(_layout.Tracks.Select(t => NumberedTrack.Match(t.Name))
                                                    .Where(m => m.Success && m.Groups["use"].Value == "O")
                                                    .Select(m => m.Groups["yard"].Value));
        // Only the platforms the map names: those of Passenger Jobs make masts, and leave the number of signals as it was.
        var passenger = new HashSet<string>(_layout.Tracks.Select(t => NumberedTrack.Match(t.Name))
                                                   .Where(m => m.Success && m.Groups["use"].Value == "LP")
                                                   .Select(m => m.Groups["yard"].Value));

        // The key is the side of the switch a train leaves through, so the walk from it runs back along the track.
        foreach (var pair in _links)
        {
            var link = pair.Value;
            var service = link.Category == TrackCategory.Service && !link.Mainline;
            if (!service && link.YardTrack == null) continue;

            // No signal where the only way on leads to more sidings.
            if (!service && !ReachesMainline(pair.Key)) continue;

            var yard = link.YardTrack == null ? "" : NumberedTrack.Match(link.YardTrack).Groups["yard"].Value;
            var room = passenger.Contains(yard) || (departures.Contains(yard) && link.To is { } far && ReachesMainline(far)) ? DEPARTURE_LEAD_ROOM : YARD_LEAD_ROOM;
            var at = pair.Key;
            var best = at;
            var visited = new HashSet<(int, int)> { at };

            // Follow the train on for as long as its way only joins others.
            while (at.Port != 0 && !JoinsRunningLine(at.Switch, 3 - at.Port) && _links[(at.Switch, 0)].To is { } next && visited.Add(next))
            {
                var onward = _links[next];
                if (onward.Category == TrackCategory.Abandoned || onward.YardTrack != null) break;
                if (onward.Through || (onward.Mainline && onward.Length >= LEAD_ROOM && (!onward.InStation || onward.Length >= RUN_TRACK_LENGTH || TracksBehind(at.Switch) < SHARED_LEAD_TRACKS))) break;
                if (service && onward.Category != TrackCategory.Service) break;

                at = next;
                if ((service || onward.Length >= room) && Stand(onward, at.Port) != null) best = at;
            }

            var why = service ? "exit of a service area" : best == pair.Key ? "yard track exit" : "lead out of a yard";
            exits[best] = why;
            // The link of a numbered track starts at the switch its trains leave by.
            if (link.YardTrack != null && link.Parts.Any(part => IsPlatform(part.Track))) _platformExits.Add(best);
        }

        return exits;
    }

    /// <summary>How many numbered tracks join into one at this switch.</summary>
    private int TracksBehind(int switchIndex)
    {
        var open = new Stack<(int Switch, int Port)>([(switchIndex, 1), (switchIndex, 2)]);
        var visited = new HashSet<(int, int)>();
        var tracks = new HashSet<string>();

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            var link = _links[at];
            if (link.YardTrack != null) tracks.Add(link.YardTrack);
            else if (link.Length < RUN_TRACK_LENGTH && link.To is { } to)
            {
                for (var exit = 0; exit < _layout.Switches[to.Switch].Ports.Length; exit++)
                {
                    if ((to.Port == 0) != (exit == 0)) open.Push((to.Switch, exit));
                }
            }
        }

        return tracks.Count;
    }

    /// <summary>The open line, or a through track of a yard.</summary>
    private static bool IsRunningLine(Link link) => (link.Mainline && !link.InStation) || link.Through;

    /// <summary>Whether this side of a switch leads to a running line over nothing but the short pieces of a ladder.</summary>
    private bool JoinsRunningLine(int switchIndex, int port)
    {
        var open = new Stack<(int Switch, int Port)>([(switchIndex, port)]);
        var visited = new HashSet<(int, int)>();

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            var link = _links[at];
            if (IsRunningLine(link)) return true;
            if (link.Length >= LEAD_ROOM || link.YardTrack != null || link.To is not { } to) continue;

            for (var exit = 0; exit < _layout.Switches[to.Switch].Ports.Length; exit++)
            {
                if ((to.Port == 0) != (exit == 0)) open.Push((to.Switch, exit));
            }
        }

        return false;
    }

    /// <summary>Whether a train that reaches this side of a switch can go on to the mainline without reversing.</summary>
    private bool ReachesMainline((int Switch, int Port) from)
    {
        var open = new Stack<(int Switch, int Port)>([from]);
        var visited = new HashSet<(int, int)>();

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            for (var exit = 0; exit < _layout.Switches[at.Switch].Ports.Length; exit++)
            {
                if ((at.Port == 0) == (exit == 0)) continue;

                var onward = _links[(at.Switch, exit)];
                if (onward.Mainline) return true;
                if (onward.To is { } next) open.Push(next);
            }
        }

        return false;
    }

    private (bool Needed, string Why) Judge(int switchIndex, Link link)
    {
        // Numbered tracks and service areas have their signals where Exits puts them.
        if (link.YardTrack != null) return (false, "served by the signal on its lead");

        if (link.Category == TrackCategory.Spur) return (false, "spur");

        if (link.Category == TrackCategory.Abandoned) return (false, "abandoned track");

        if (link.Category == TrackCategory.Service && !link.Mainline) return (false, "inside a service area");

        if (link.Through && link.To != null) return (true, "through track");

        if (_handThrown.Contains(switchIndex)) return (false, "switch inside a hand-thrown yard");

        if (link.To is not { } to) return (false, "dead end that is not a yard track");

        if (link.InStation && !link.Mainline)
        {
            return link.Length >= Math.Max(RUN_TRACK_LENGTH, _trainLength)
                ? (true, RUN_TRACK)
                : (false, "inside a station, off its mainline");
        }

        // Inside a station only a road long enough to be a run track is signalled, the rest belongs to the interlockings.
        var shortest = link.InStation ? Math.Max(RUN_TRACK_LENGTH, _trainLength) : _trainLength;

        return link.Length >= shortest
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

        public TrackCategory Category;

        /// <summary>Whether any of it is open line, or the mainline through a station.</summary>
        public bool Mainline;

        public bool InStation;

        /// <summary>A yard's through track, "--" in its name.</summary>
        public bool Through => Name.StartsWith("[Y]") && Name.Contains("[--]") && Length >= THROUGH_LENGTH;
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

            var length = TrackLayout.Length(current);
            link.Length += length;

            var info = _map.Tracks[track];
            link.Mainline |= info.Mainline;

            // The pieces inside a switch say nothing about what the track is, unless there is nothing else.
            if (current.Name.StartsWith("[track")) length = 0.0;
            if (length > longest)
            {
                longest = length;
                link.Name = current.Name;
                link.Category = info.Category;
                link.InStation = info.InStation;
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

                // A route into a spur only ever shows stop.
                if (_links[(at.Switch, exit)].Category == TrackCategory.Spur) continue;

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

    private readonly record struct Spot(int Track, int Point, bool Forward, bool Dwarf, double Distance)
    {
        public string Reason { get; init; } = "";
        public bool LastResort { get; init; }
    }

    /// <summary>The first place next to the track, going away from the switch, that is clear of all other tracks.</summary>
    private Spot? Stand(Link link, int port, bool runTrack = false, bool platform = false)
    {
        var dwarf = Find(link, port, TRACK_CLEARANCE, DWARF_CLEARANCE, true)
                    ?? Find(link, port, TIGHT_CLEARANCE, DWARF_CLEARANCE, true)
                    ?? Find(link, port, SQUEEZED_CLEARANCE, DWARF_CLEARANCE, true);
        // A numbered track, a lead and a siding are not passthrough, so they get dwarfs.
        var mainline = link.Mainline && link.YardTrack == null;
        if (!mainline && !link.Through && !runTrack && !platform) return dwarf is { } off ? off with { Reason = "not a passthrough track or the mainline" } : null;

        var mast = Find(link, port, TRACK_CLEARANCE, MAST_CLEARANCE, false)
                   ?? Find(link, port, TIGHT_CLEARANCE, MAST_CLEARANCE, false);

        if (platform && mast is { } departure) return departure with { Reason = "exit from a passenger platform" };

        // In a yard, a mast that would have to stand much farther back than a dwarf counts as having limited space.
        if (link.InStation && !link.Mainline && dwarf is { } near && (mast == null || mast.Value.Distance > near.Distance + 30.0))
        {
            return near with { Reason = "limited space for a mast" };
        }

        if (mast is { } tall) return tall with { Reason = link.Mainline ? "mainline" : "passthrough track with room" };

        return dwarf is { } last ? last with { Reason = "no room for a mast anywhere, last resort", LastResort = true } : null;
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
                if (previous is { } last) walked += TrackLayout.Distance(last, p);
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
