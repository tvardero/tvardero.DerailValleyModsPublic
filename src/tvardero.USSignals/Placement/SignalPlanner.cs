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
                                     string Governs, string Rule, string KindReason, bool LastResort)
{
    /// <summary>The tracks that cross the signal's own between it and its switch.</summary>
    public int[] Crossed { get; init; } = [];

    /// <summary>How far to the side of its track the signal stands, where that is not the usual distance.</summary>
    public double? Offset { get; init; }
}

/// <summary>A side of a switch that was considered and got no signal.</summary>
internal sealed record SkippedSignal(int Switch, int Port, string Governs, string Reason);

internal sealed record SignalPlan(List<PlannedSignal> Signals, List<SkippedSignal> Skipped, StationMap Map,
                                  SignalPlacementVariables Variables)
{
    /// <summary>Places that should have a signal, but have no room for one.</summary>
    public int NoRoom => Skipped.Count(s => s.Reason == SignalPlanner.NO_ROOM);
}

/// <summary>
/// Decides where signals stand, the way a US railroad would:
/// <list type="bullet">
/// <item>Switches close to each other form one interlocking. Signals stand on the tracks that enter it, not inside it.</item>
/// <item>A yard has signals on its tracks and ladder only if the mainline runs through it, as <see cref="StationMap" /> sorts it.
/// Every other yard and every service area has none inside and none facing in, only one on each way out, at the last place
/// before the mainline that all trains from a track pass.</item>
/// <item>Numbered tracks of a signalled yard that join into one lead share a signal on it. Where a ladder runs straight into the
/// mainline, and in yards that trains depart from, each track has its own.</item>
/// <item>A signalled yard's through track and a long road through a station are signalled at both ends.</item>
/// <item>A station that hangs off a junction by a single short line, and has no passenger platform of the game, has one signal
/// out on that line and one into the station, and no others. One at the end of a branch line is signalled like any other.</item>
/// <item>A spur has no signals, not even at its exit, and neither has abandoned track.</item>
/// <item>The buffer end of a track gets no signal.</item>
/// <item>A signal stands to the right of its track, behind the point where it would foul the neighbouring one.</item>
/// <item>The mainline, through tracks and platform exits have masts, everything else dwarfs.</item>
/// </list>
/// </summary>
internal sealed class SignalPlanner
{
    public const string NO_ROOM = "no room clear of the neighbouring tracks";

    private const string RUN_TRACK = "run track through a station";

    private const string PLATFORM_EXIT = "exit from a passenger platform";

    private const double CELL = 8.0;

    /// <summary>How far from its track the place of a rural platform may be.</summary>
    private const double PLATFORM_REACH = 15.0;

    /// <summary>A track of a station, numbered or not. The station is the game's code for it.</summary>
    private static readonly Regex StationTrack = new(@"^\[Y\]_\[(?<station>\w+)\]_");

    /// <summary>A track id of the game, such as "HB-F1LP" for "[Y]_[HB]_[F-01-LP]".</summary>
    private static readonly Regex TrackId = new(@"^(?<station>\w+)-(?<yard>[A-Z])(?<number>\d+)(?<use>[A-Z]+)$");

    private readonly TrackLayout _layout;
    private readonly SignalPlacementVariables _variables;

    /// <summary>Passenger platform tracks besides those named "-LP".</summary>
    private readonly HashSet<int> _platforms = [];
    private readonly Dictionary<(int Switch, int Port), Link> _links = [];
    private readonly Dictionary<(int X, int Z), List<(int Track, int Point)>> _grid = [];
    private readonly HashSet<int> _handThrown = [];

    /// <summary>The two signals on the line of a station that hangs off a single one.</summary>
    private readonly Dictionary<(int Switch, int Port), string> _singleLine = [];

    /// <summary>The sides of switches in such a station.</summary>
    private readonly HashSet<(int Switch, int Port)> _behindSingleLine = [];

    /// <summary>The signals that trains leaving a platform or a yard track on the mainline come to first, which are masts.</summary>
    private readonly Dictionary<(int Switch, int Port), string> _mastExits = [];
    private StationMap _map = null!;
    private static readonly Regex NumberedTrack = StationMap.NumberedTrack;

    private SignalPlanner(TrackLayout layout, SignalPlacementVariables variables) => (_layout, _variables) = (layout, variables);

    /// <param name="layout">The railway.</param>
    /// <param name="variables">The distances and counts to place by.</param>
    /// <param name="platforms">
    /// Further passenger platforms, separated by ";": track ids such as "HB-F1LP", or places "x,y,z" next to a track.
    /// </param>
    public static SignalPlan Plan(TrackLayout layout, SignalPlacementVariables variables, string platforms = "")
    {
        var planner = new SignalPlanner(layout, variables);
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
        _map = StationMap.Build(_layout, _variables, _platforms);
        BuildGrid();
        BuildLinks();
        FindCrossings();
        FindHandThrown();
        MarkOrdinary();
        FindSingleLineStations();

        var places = new List<(int Switch, int Port, string Rule)>();
        var skipped = new List<SkippedSignal>();
        var exits = Exits();
        foreach (var pair in _links)
        {
            var (needed, why) = _singleLine.TryGetValue(pair.Key, out var line) ? (true, line)
                : _behindSingleLine.Contains(pair.Key) ? (false, "in a station behind a single line")
                : exits.TryGetValue(pair.Key, out var exit) ? (true, exit)
                : IsClosed(pair.Value) ? (false, "inside a yard with signals only on its ways out")
                : Judge(pair.Key.Switch, pair.Value);
            if (needed) places.Add((pair.Key.Switch, pair.Key.Port, why));
            else skipped.Add(new SkippedSignal(pair.Key.Switch, pair.Key.Port, pair.Value.Governs, why));
        }

        BehindCrossings(places);
        places.Sort();
        var signalled = new HashSet<(int, int)>(places.Select(p => (p.Switch, p.Port)));
        var signals = new List<PlannedSignal>();

        foreach (var (switchIndex, port, rule) in places)
        {
            var link = _links[(switchIndex, port)];
            var mast = _mastExits.TryGetValue((switchIndex, port), out var because) ? because : MastFor(link);
            // A station's single line can be too short to clear the tracks beside it. Its signals stand there all the same.
            if ((Stand(link, port, mast) ?? (_singleLine.ContainsKey((switchIndex, port)) ? Squeeze(link, port) : null) ?? Between(link, port)) is not { } spot)
            {
                skipped.Add(new SkippedSignal(switchIndex, port, link.Governs, NO_ROOM));
                continue;
            }

            var routes = HasDivergingRoute(switchIndex, port, signalled) ? 2 : 1;
            var crossed = link.Crossings.Where(c => c.At < spot.Distance && link.Parts.All(part => part.Track != c.Other))
                              .Select(c => c.Other)
                              .Distinct()
                              .ToArray();
            signals.Add(new PlannedSignal(switchIndex, port, spot.Track, spot.Point, spot.Forward, spot.Dwarf, routes, link.Governs, rule, spot.Reason, spot.LastResort)
            {
                Crossed = crossed,
                Offset = spot.Offset,
            });
        }

        return new SignalPlan(signals, skipped, _map, _variables);
    }

    /// <summary>
    /// Where crossings leave no room for a signal before its switch, it goes behind that switch, on each way that leads to it.
    /// </summary>
    private void BehindCrossings(List<(int Switch, int Port, string Rule)> places)
    {
        var taken = new HashSet<(int, int)>(places.Select(p => (p.Switch, p.Port)));
        // Those moved back, which may have to move back once more where the legs run close together.
        var moved = new HashSet<(int, int)>();
        for (var i = 0; i < places.Count; i++)
        {
            var (switchIndex, port, rule) = places[i];
            var link = _links[(switchIndex, port)];
            if ((link.Crossings.Count == 0 && !moved.Contains((switchIndex, port))) || link.To is not { } far || Stand(link, port) != null
                || (_singleLine.ContainsKey((switchIndex, port)) && Squeeze(link, port) != null))
            {
                continue;
            }

            var behind = Enumerable.Range(0, _layout.Switches[far.Switch].Ports.Length)
                                   .Where(p => (far.Port == 0) != (p == 0) && taken.Add((far.Switch, p)))
                                   .ToList();
            if (behind.Count == 0) continue;

            places.RemoveAt(i--);
            foreach (var p in behind)
            {
                places.Add((far.Switch, p, rule));
                moved.Add((far.Switch, p));
                // A station's single line is as short behind the switch.
                if (_singleLine.TryGetValue((switchIndex, port), out var line)) _singleLine[(far.Switch, p)] = line;
            }
        }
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
        // Only the platforms the map names: those of Passenger Jobs do not change how much room a lead needs.
        var passenger = new HashSet<string>(_layout.Tracks.Select(t => NumberedTrack.Match(t.Name))
                                                   .Where(m => m.Success && m.Groups["use"].Value == "LP")
                                                   .Select(m => m.Groups["yard"].Value));

        // The key is the side of the switch a train leaves through, so the walk from it runs back along the track.
        foreach (var pair in _links)
        {
            var link = pair.Value;
            if (IsClosed(link)) continue;

            // No signal where the only way on leads to more sidings.
            if (link.YardTrack == null || !ReachesMainline(pair.Key)) continue;

            var yard = Yard(link.YardTrack);
            var room = passenger.Contains(yard) || (departures.Contains(yard) && link.To is { } far && ReachesMainline(far))
                ? _variables.DepartureLeadLength
                : _variables.YardLeadLength;
            var at = pair.Key;
            var best = at;
            var visited = new HashSet<(int, int)> { at };

            // Follow the train on for as long as its way only joins others.
            while (at.Port != 0 && !JoinsRunningLine(at.Switch, 3 - at.Port) && _links[(at.Switch, 0)].To is { } next && visited.Add(next))
            {
                var onward = _links[next];
                if (onward.Category == TrackCategory.Abandoned || onward.YardTrack != null) break;
                if (onward.Through || (onward.Mainline && onward.Length >= _variables.SharedLeadLength && (!onward.InStation || onward.Length >= _variables.RunTrackLength || TracksBehind(at.Switch) < _variables.SharedLeadTracks))) break;

                at = next;
                if (onward.Length >= room && Stand(onward, at.Port) != null) best = at;
            }

            exits[best] = best == pair.Key ? "yard track exit" : "lead out of a yard";
            // The link of a numbered track starts at the switch its trains leave by.
            if (MastFor(link) is { } mast && (!_mastExits.ContainsKey(best) || mast == PLATFORM_EXIT)) _mastExits[best] = mast;
        }

        ClosedExits(exits);
        return exits;
    }

    /// <summary>
    /// The signals of the yards without the mainline and of the service areas. Trains from each track get one at the last place
    /// that all their ways to the mainline pass. A signal that another one follows on every way is left out.
    /// </summary>
    private void ClosedExits(Dictionary<(int Switch, int Port), string> exits)
    {
        var found = new Dictionary<(int Switch, int Port), string>();
        foreach (var pair in _links)
        {
            var link = pair.Value;
            if (!IsClosed(link) || (link.YardTrack == null && link.Category != TrackCategory.Service)) continue;

            // Ways that run through another yard track count only if there are no others.
            var past = false;
            var reached = Reach(pair.Key, past, null, out var leaves);
            if (!leaves) reached = Reach(pair.Key, past = true, null, out leaves);
            if (!leaves) continue;

            // The places that every way passes, nearest to the mainline first.
            var spot = reached.AsEnumerable()
                              .Reverse()
                              .Where(side => side == pair.Key || !LeavesWithout(pair.Key, past, [side]))
                              .Where(side => (_links[side].YardTrack != null || _links[side].Length >= _variables.YardLeadLength)
                                             && Stand(_links[side], side.Port) != null)
                              .Cast<(int Switch, int Port)?>()
                              .FirstOrDefault() ?? pair.Key;

            found[spot] = _links[spot].Category == TrackCategory.Service ? "exit of a service area"
                : _links[spot].YardTrack != null ? "yard track exit"
                : "lead out of a yard";
        }

        foreach (var side in found.Keys.OrderBy(side => side).ToList())
        {
            var others = new HashSet<(int Switch, int Port)>(found.Keys.Where(other => other != side && Stand(_links[other], other.Port) != null));
            if (!LeavesWithout(side, false, others) && !LeavesWithout(side, true, others)) found.Remove(side);
        }

        foreach (var pair in found) exits[pair.Key] = pair.Value;
    }

    /// <summary>Whether trains on this side can get out of the closed yard without passing any of the places given.</summary>
    private bool LeavesWithout((int Switch, int Port) from, bool past, HashSet<(int Switch, int Port)> without)
    {
        Reach(from, past, without, out var leaves);
        return leaves;
    }

    /// <summary>
    /// Where a train can go inside the closed yard from here, nearest first, and whether it can get from there to the mainline.
    /// The first place never counts as one to avoid.
    /// </summary>
    private List<(int Switch, int Port)> Reach((int Switch, int Port) from, bool past, HashSet<(int Switch, int Port)>? without,
                                               out bool leaves)
    {
        var reached = new List<(int Switch, int Port)> { from };
        var seen = new HashSet<(int, int)> { from };
        leaves = false;

        for (var i = 0; i < reached.Count; i++)
        {
            var at = reached[i];
            for (var exit = 0; exit < _layout.Switches[at.Switch].Ports.Length; exit++)
            {
                if ((at.Port == 0) == (exit == 0)) continue;

                var onward = _links[(at.Switch, exit)];
                if (onward.Category is TrackCategory.Spur or TrackCategory.Abandoned) continue;
                if (!IsClosed(onward))
                {
                    leaves |= onward.Mainline || (onward.To is { } beyond && ReachesMainline(beyond));
                }
                else if ((past || onward.YardTrack == null) && onward.To is { } next && without?.Contains(next) != true && seen.Add(next))
                {
                    reached.Add(next);
                }
            }
        }

        return reached;
    }

    /// <summary>A link of a yard without the mainline or of a service area, which has no signals inside.</summary>
    private bool IsClosed(Link link) =>
        link.YardTrack != null
            ? !_map.MainlineYards.Contains(Yard(link.YardTrack))
            : !link.Mainline && link.Parts.Any(part => _map.Tracks[part.Track].Kind == TrackKind.Other)
                             && link.Parts.All(part => _map.Tracks[part.Track].Kind != TrackKind.MainlineYard);

    private static string Yard(string numberedTrack) => NumberedTrack.Match(numberedTrack).Groups["yard"].Value;

    /// <summary>Without signals of its own, a yard's through track is just one more of its tracks.</summary>
    private void MarkOrdinary()
    {
        foreach (var link in _links.Values)
        {
            // The passthrough track itself says whose it is, not the short pieces at its ends.
            link.Ordinary = link.YardTrack == null
                            && link.Parts.Any(part => _layout.Tracks[part.Track].Name.Contains("[--]")
                                                      && TrackLayout.Length(_layout.Tracks[part.Track]) >= _variables.PassthroughLength
                                                      && _map.Tracks[part.Track].Kind == TrackKind.Other);
        }
    }

    /// <summary>
    /// Finds the stations that one line cuts off from every other station, taking for each the line farthest from it. If that line
    /// is long, it is a branch line and the station is left as it is.
    /// </summary>
    private void FindSingleLineStations()
    {
        var tracks = Enumerable.Range(0, _layout.Tracks.Count)
                               .Where(t => _map.Tracks[t].Category != TrackCategory.Abandoned)
                               .Select(t => (Track: t, Match: StationTrack.Match(_layout.Tracks[t].Name)))
                               .Where(t => t.Match.Success)
                               .ToDictionary(t => t.Track, t => t.Match.Groups["station"].Value);
        var sizes = tracks.Values.GroupBy(station => station).ToDictionary(g => g.Key, g => g.Count());
        var found = new List<(string Station, HashSet<int> Side, (int Switch, int Port) In, (int Switch, int Port) Out)>();

        foreach (var pair in _links)
        {
            if (pair.Value.To is not { } far || pair.Value.Parts.Any(part => tracks.ContainsKey(part.Track))) continue;
            if (Side(pair.Key, far) is not { } side) continue;

            var inside = new HashSet<int>(side.SelectMany(s => Enumerable.Range(0, _layout.Switches[s].Ports.Length)
                                                                          .SelectMany(p => _links[(s, p)].Parts))
                                              .Select(part => part.Track)
                                              .Where(tracks.ContainsKey));
            var stations = inside.Select(t => tracks[t]).Distinct().ToList();
            if (stations.Count != 1 || inside.Count != sizes[stations[0]]) continue;

            found.Add((stations[0], side, pair.Key, far));
        }

        foreach (var station in found.GroupBy(line => line.Station))
        {
            var lines = station.OrderByDescending(line => line.Side.Count).ToList();
            if (_links[lines[0].In].Length >= _variables.RunTrackLength) continue;

            var (_, side, into, outOf) = lines[0];
            var sides = side.SelectMany(s => Enumerable.Range(0, _layout.Switches[s].Ports.Length).Select(p => (Switch: s, Port: p))).ToList();

            // Trains leave from the platforms the game names, so those stations are signalled in full.
            if (sides.SelectMany(at => _links[at].Parts)
                     .Any(part => NumberedTrack.Match(_layout.Tracks[part.Track].Name) is { Success: true } m && m.Groups["use"].Value == "LP"))
            {
                continue;
            }

            _behindSingleLine.UnionWith(sides);
            _singleLine[outOf] = "way out of a station on a single line";
            _singleLine[into] = "way into a station on a single line";
        }
    }

    /// <summary>The switches on the near side of a link, or null if there is another way to its far end.</summary>
    private HashSet<int>? Side((int Switch, int Port) near, (int Switch, int Port) far)
    {
        var side = new HashSet<int> { near.Switch };
        var open = new Stack<int>(side);
        if (near.Switch == far.Switch) return null;

        while (open.Count > 0)
        {
            var at = open.Pop();
            for (var p = 0; p < _layout.Switches[at].Ports.Length; p++)
            {
                if ((at, p) == near || _links[(at, p)].To is not { } next) continue;
                if (next.Switch == far.Switch) return null;
                if (side.Add(next.Switch)) open.Push(next.Switch);
            }
        }

        return side;
    }

    /// <summary>A numbered yard track that the mainline runs over.</summary>
    private bool OnMainline(int track) => _map.Tracks[track].Mainline && NumberedTrack.IsMatch(_layout.Tracks[track].Name);

    /// <summary>Why trains leaving along this numbered track come to a mast, if they do.</summary>
    private string? MastFor(Link link)
    {
        if (link.Parts.Any(part => IsPlatform(part.Track))) return PLATFORM_EXIT;

        // Only in a yard with signals of its own: the others have just their ways out.
        return link.Parts.Any(part => OnMainline(part.Track) && _map.MainlineYards.Contains(Yard(_layout.Tracks[part.Track].Name)))
            ? "exit from a yard track on the mainline"
            : null;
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
            else if (link.Length < _variables.RunTrackLength && link.To is { } to)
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
            if (link.Length >= _variables.SharedLeadLength || link.YardTrack != null || link.To is not { } to) continue;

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
            return link.Length >= Math.Max(_variables.RunTrackLength, _variables.TrainLength)
                ? (true, RUN_TRACK)
                : (false, "inside a station, off its mainline");
        }

        // Inside a station only a road long enough to be a run track is signalled, the rest belongs to the interlockings.
        var shortest = link.InStation ? Math.Max(_variables.RunTrackLength, _variables.TrainLength) : _variables.TrainLength;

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

        /// <summary>Whether its "--" track counts as one more track of its yard.</summary>
        public bool Ordinary;

        /// <summary>A yard's through track, "--" in its name.</summary>
        public bool Through => !Ordinary && Name.StartsWith("[Y]") && Name.Contains("[--]") && Length >= PassthroughLength;

        public double PassthroughLength;

        /// <summary>How far from the switch the rail crossings are.</summary>
        public readonly List<(double At, int Other)> Crossings = [];
    }

    private void BuildLinks()
    {
        for (var s = 0; s < _layout.Switches.Count; s++)
        {
            var ports = _layout.Switches[s].Ports;
            for (var p = 0; p < ports.Length; p++) _links[(s, p)] = Walk(ports[p].Track, ports[p].Start);
        }
    }

    /// <summary>Notes on each link how far from its switch the rail crossings on it are.</summary>
    private void FindCrossings()
    {
        var crossings = Crossings.Find(_layout).ToLookup(c => c.Track);
        foreach (var link in _links.Values)
        {
            var before = 0.0;
            foreach (var (track, forward) in link.Parts)
            {
                var length = TrackLayout.Length(_layout.Tracks[track]);
                link.Crossings.AddRange(crossings[track].Select(c => (before + (forward ? c.Distance : length - c.Distance), c.Other)));
                before += length;
            }

            link.Crossings.Sort();
        }
    }

    /// <summary>Follows the track away from a switch until the next switch or the end of the line.</summary>
    private Link Walk(int track, bool fromStart)
    {
        var link = new Link { PassthroughLength = _variables.PassthroughLength };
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

            while (bridge && open.Count > 0 && side.Count <= _variables.HandThrownSwitches)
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

            if (bridge && side.Count <= _variables.HandThrownSwitches) _handThrown.UnionWith(side);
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
        public double? Offset { get; init; }
    }

    /// <summary>The first place next to the track, going away from the switch, that is clear of all other tracks.</summary>
    private Spot? Stand(Link link, int port, string? mastBecause = null)
    {
        // No signal faces into a closed yard, so one on its lead may stand past the middle.
        var whole = link.YardTrack == null && IsClosed(link);
        var dwarf = Find(link, port, _variables.TrackClearance, _variables.DwarfClearance, true, whole)
                    ?? Find(link, port, _variables.TightTrackClearance, _variables.DwarfClearance, true, whole)
                    ?? Find(link, port, _variables.SqueezedTrackClearance, _variables.DwarfClearance, true, whole);
        // A numbered track, a lead and a siding are not passthrough, so they get dwarfs.
        var mainline = link.Mainline && link.YardTrack == null;
        if (!mainline && !link.Through && mastBecause == null) return dwarf is { } off ? off with { Reason = "not a passthrough track or the mainline" } : null;

        var mast = Find(link, port, _variables.TrackClearance, _variables.MastClearance, false)
                   ?? Find(link, port, _variables.TightTrackClearance, _variables.MastClearance, false);

        if (mastBecause != null && mast is { } departure) return departure with { Reason = mastBecause };

        // In a yard, a mast that would have to stand much farther back than a dwarf counts as having limited space.
        if (link.InStation && !link.Mainline && dwarf is { } near && (mast == null || mast.Value.Distance > near.Distance + _variables.MastExtraDistance))
        {
            return near with { Reason = "limited space for a mast" };
        }

        if (mast is { } tall) return tall with { Reason = link.Mainline ? "mainline" : "passthrough track with room" };

        return dwarf is { } last ? last with { Reason = "no room for a mast anywhere, last resort", LastResort = true } : null;
    }

    private Spot? Squeeze(Link link, int port) =>
        Find(link, port, 0.0, _variables.DwarfClearance, true, true) is { } spot
            ? spot with { Reason = "a short single line, too close to clear the tracks beside it", LastResort = true }
            : null;

    /// <summary>
    /// Where tracks are too close for a signal at its usual distance anywhere, a dwarf stands nearer its own track, in the
    /// middle of the gap to the next one.
    /// </summary>
    private Spot? Between(Link link, int port) =>
        Find(link, port, _variables.SqueezedTrackClearance, _variables.SqueezedSignalOffset, true, offset: _variables.SqueezedSignalOffset) is { } spot
            ? spot with { Reason = "no room at the usual distance, in the middle between the tracks", LastResort = true }
            : null;

    private Spot? Find(Link link, int port, double fouling, double clearance, bool dwarf, bool whole = false, double? offset = null)
    {
        var side = offset ?? _variables.SignalOffset;
        // With a switch at both ends, a signal past the middle would belong to the other end.
        var limit = link.To == null || whole ? link.Length : link.Length / 2.0;
        double first = port == 0 ? _variables.FacingSwitchGap : _variables.TrailingSwitchGap;
        var own = new HashSet<int>(link.Parts.Select(part => part.Track));

        // A train held here must not stand on a crossing, so the signal goes behind all that are close.
        var held = 0.0;
        foreach (var (at, _) in link.Crossings)
            if (at <= Math.Max(held, first) + _variables.CrossingReach) held = at;

        if (held > 0.0) (first, limit) = (Math.Max(first, held + _variables.TrackClearance), link.Length);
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
                if (walked > Math.Min(first + _variables.SignalSearchLength, limit)) return null;

                var before = points[Math.Max(i - 1, 0)];
                var after = points[Math.Min(i + 1, points.Length - 1)];
                var (ax, az) = forward ? (after.X - before.X, after.Z - before.Z) : (before.X - after.X, before.Z - after.Z);
                var size = Math.Sqrt(ax * ax + az * az);
                if (size < 1e-6) continue;

                // The signal faces away from the switch, towards the train, and stands on the train's right.
                var signal = new Point3(p.X - az / size * side, p.Y, p.Z + ax / size * side);
                if (!TrackWithin(p, fouling, own) && !TrackWithin(signal, clearance, own))
                {
                    return new Spot(track, i, forward, dwarf, walked) { Offset = offset };
                }
            }
        }

        return null;
    }

    #endregion
}
