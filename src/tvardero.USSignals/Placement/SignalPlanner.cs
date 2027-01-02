namespace tvardero.USSignals.Placement;

/// <summary>One signal to build.</summary>
/// <param name="Switch">The first switch its trains come to, or -1 if the track ends before one.</param>
/// <param name="Port">The side of that switch they arrive at: 0 for facing point moves, a leg for trailing moves.</param>
/// <param name="Track">The track the signal stands next to.</param>
/// <param name="Point">Index into that track's points.</param>
/// <param name="AwayIsForward">Whether going against its trains means going towards the end of that track.</param>
/// <param name="Routes">2 if some route from here runs over the diverging leg of a switch.</param>
/// <param name="Governs">The name of the line or yard track whose trains the signal is for.</param>
/// <param name="Rule">Why there is a signal here.</param>
/// <param name="KindReason">What is wrong with the place, or empty.</param>
/// <param name="LastResort">Whether the place breaks a rule, for the reason above.</param>
internal sealed record PlannedSignal(int Switch, int Port, int Track, int Point, bool AwayIsForward, bool Dwarf, int Routes,
                                     string Governs, string Rule, string KindReason, bool LastResort)
{
    /// <summary>The tracks between the signal and its switch that cross its own, or lie there.</summary>
    public int[] Crossed { get; init; } = [];

    /// <summary>How far to the side of the middle of its track the signal stands.</summary>
    public double Offset { get; init; }

    /// <summary>
    /// Whether another signal of the same direction stands between this one and the switch. DV Signals knows only one signal
    /// on each side of a switch, which is that other one.
    /// </summary>
    public bool Advance { get; init; }
}

/// <summary>A place that should or could have a signal and got none.</summary>
internal sealed record SkippedSignal(Point3 At, string Track, string Reason);

internal sealed record SignalPlan(List<PlannedSignal> Signals, List<SkippedSignal> Skipped, StationMap Map)
{
    /// <summary>Signals that have no room where they stand, or no clear place at all.</summary>
    public int NoRoom => Signals.Count(s => s.LastResort);
}

/// <summary>
/// Decides where signals stand, as js/sim/signals.js of the community map fork does.
/// <para>Outside stations:</para>
/// <list type="bullet">
/// <item>Spurs get none, neither inside nor on their exit to the mainline.</item>
/// <item>One stands before every post entry.</item>
/// <item>Inside posts, a road at least a train long has one at both of its ends.</item>
/// <item>One stands at every station entry.</item>
/// <item>Then entry signals with less than a minimal block of track before them are dropped, and those inside posts with less
/// than a train length of it.</item>
/// </list>
/// <para>Inside stations:</para>
/// <list type="bullet">
/// <item>Every segment at least as long as a passthrough track of a mainline named yard or passthrough track is signalled at
/// both ends. Switches and crossings cut a track into segments.</item>
/// <item>Switches on the mainline are signalled, except a station's entry switches and yard switches. Exits from other tracks
/// onto the mainline and all rail crossings are signalled.</item>
/// <item>On the mainline a signal with less than a train length of track before it is dropped, or on a named yard or
/// passthrough track with less than a passthrough track length. Off the mainline one with less than a locomotive length moves
/// back until it has that much.</item>
/// <item>Signals off the mainline are dwarfs. A mainline one is a dwarf where a mast has no room and either the track behind
/// it leads to a dead end or trains run at medium speed or less up to the next signal.</item>
/// </list>
/// <para>
/// A signal stands at least the minimal junction clearance before the switch ahead of it, from the toe as from a leg.
/// </para>
/// <para>
/// Anywhere, a signal with another for the same direction behind it on the track, with no switch between and within the length
/// its check looks at, is dropped.
/// </para>
/// </summary>
internal sealed class SignalPlanner
{
    /// <summary>How far past the place a signal protects tracks count as the way ahead, not as ones to stay clear of.</summary>
    private const double AHEAD_REACH = 15;

    private const double STEP = 0.5;

    /// <summary>How far back from its node the place where a signal is clear is looked for.</summary>
    private const double SEARCH_REACH = 300;

    /// <summary>How far past where a train is clear a signal inside a station may go to be clear itself.</summary>
    private const double ROOM_REACH = 30;

    /// <summary>How far back a signal inside a station may be moved.</summary>
    private const double MOVE_REACH = 1000;

    /// <summary>Signals of one direction this near each other on a track are one.</summary>
    private const double SAME_SIGNAL = 3;

    /// <summary>Signals of one direction following each other this closely are a double.</summary>
    private const double DOUBLE_REACH = 10;

    /// <summary>The highest speed that is still medium.</summary>
    private const int MEDIUM_SPEED = 59;

    private const double CELL = 8;

    private const string POST_ENTRY = "before a post entry";
    private const string STATION_ENTRY = "station entry";
    private const string POST_ROAD = "end of a post road that holds a train";
    private const string PASSTHROUGH = "mainline yard or passthrough track";
    private const string MAINLINE_SWITCH = "switch on the mainline";
    private const string EXIT = "exit to the mainline";
    private const string CROSSING = "rail crossing";

    /// <summary>A signal standing on a track, <see cref="D" /> metres before the node it faces.</summary>
    private sealed class Standing
    {
        public int Track;
        public int To;
        public double D;
        public bool Dwarf;
        public bool Inside;
        public bool OnMain;
        public string Rule = "";
        public string Note = "";

        /// <summary>The track and node it was looked for from, and how far before the node the search began.</summary>
        public (int First, int Node, double Start) Origin;
    }

    private readonly record struct Place(Point3 At, double Dx, double Dz);

    private readonly StationMap _map;
    private readonly TrackLayout _layout;
    private readonly SignalPlacementVariables _v;

    /// <summary>The signals by track and the node they face, in the order the keys were first used.</summary>
    private readonly Dictionary<(int Track, int Node), List<Standing>> _standing = [];

    private readonly List<(int Track, int Node)> _keys = [];
    private readonly List<SkippedSignal> _dropped = [];
    private readonly Dictionary<(int X, int Z), List<(int Track, Point3 At)>> _cells = [];

    private SignalPlanner(StationMap map) => (_map, _layout, _v) = (map, map.Layout, map.Variables);

    public static SignalPlan Plan(StationMap map) => new SignalPlanner(map).Run();

    private SignalPlan Run()
    {
        for (var t = 0; t < _layout.Tracks.Count; t++)
        foreach (var p in _layout.Tracks[t].Points)
        {
            var key = Cell(p.X, p.Z);
            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = [];
            list.Add((t, p));
        }

        OutsideStations();
        Segments();
        SwitchesAndExits();
        RailCrossings();
        SlowToDwarf();
        Doubles();
        BehindOnTrack();
        return new SignalPlan(Signals(), Once(_dropped), _map);
    }

    private static (int X, int Z) Cell(double x, double z) => ((int)Math.Floor(x / CELL), (int)Math.Floor(z / CELL));

    /// <summary>Whether a track not among <paramref name="own" /> comes this close.</summary>
    private bool Near(Point3 at, double y, double reach, HashSet<int> own)
    {
        var (x, z) = Cell(at.X, at.Z);
        for (var i = x - 1; i <= x + 1; i++)
        for (var j = z - 1; j <= z + 1; j++)
        {
            if (!_cells.TryGetValue((i, j), out var list)) continue;

            foreach (var (track, p) in list)
            {
                if (own.Contains(track) || Math.Abs(p.Y - y) >= 4) continue;
                var (dx, dz) = (p.X - at.X, p.Z - at.Z);
                if (Math.Sqrt(dx * dx + dz * dz) < reach) return true;
            }
        }

        return false;
    }

    private bool Unsignalled(int t) => _map.Tracks[t].Category is TrackCategory.Spur or TrackCategory.Abandoned;

    private bool InStation(int t) => _map.Tracks[t].InStation;

    private bool Leads(int t, int node) => _map.Touching(node).Any(o => _map.CanPass(node, t, o));

    /// <summary>The tracks a train goes on to from this one past this node, as far as matters for clearance.</summary>
    private HashSet<int> Ahead(int from, int node)
    {
        var found = new HashSet<int>();

        void Follow(int track, int at, double travelled)
        {
            foreach (var next in _map.Touching(at))
            {
                if (found.Contains(next) || !_map.CanPass(at, track, next)) continue;
                found.Add(next);
                var total = travelled + _map.Length(next);
                if (total < AHEAD_REACH) Follow(next, _map.Other(next, at), total);
            }
        }

        Follow(from, node, 0);
        return found;
    }

    /// <summary>The point and direction of travel this far before the node a track is run towards.</summary>
    private Place PointBefore(int t, int node, double distance)
    {
        var points = _layout.Tracks[t].Points;
        var forward = _map.Ends(t).A == node;
        var left = distance;
        for (var i = 1; i < points.Length; i++)
        {
            var a = forward ? points[i - 1] : points[points.Length - i];
            var b = forward ? points[i] : points[points.Length - 1 - i];
            var length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
            if (left <= length || i == points.Length - 1)
            {
                var u = length > 0 ? Math.Min(left / length, 1) : 0;
                var size = length > 0 ? length : 1;
                var at = new Point3(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u, a.Z + (b.Z - a.Z) * u);
                return new Place(at, (a.X - b.X) / size, (a.Z - b.Z) / size);
            }

            left -= length;
        }

        throw new InvalidOperationException("A track has no points.");
    }

    /// <summary>How far the crossings of a track are before the node it is run towards.</summary>
    private IEnumerable<double> CrossingsBefore(int t, int node) =>
        _map.Crossings[t].Select(c => _map.Ends(t).A == node ? c.Distance : _map.Length(t) - c.Distance);

    /// <summary>
    /// How long the track behind a signal is, up to the previous switch, the end of the line or, where they count, the previous
    /// rail crossing.
    /// </summary>
    private double TrackBefore(int track, int node, double distance, bool withCrossings, List<int>? passed = null)
    {
        var seen = new HashSet<int> { track };
        var (t, to, from, total) = (track, node, distance, 0.0);
        while (true)
        {
            passed?.Add(t);
            if (withCrossings)
            {
                var behind = CrossingsBefore(t, to).Where(c => c > from).ToList();
                if (behind.Count > 0) return total + behind.Min() - from;
            }

            total += Math.Max(_map.Length(t) - from, 0);

            var at = _map.Other(t, to);
            var next = _map.Touching(at).Where(o => o != t).ToList();
            if (next.Count != 1 || !seen.Add(next[0])) return total;
            // Going back, the next track is run towards the node it shares with this one.
            to = at;
            t = next[0];
            from = 0;
        }
    }

    /// <summary>
    /// How far back from a signal a train stays clear of other tracks: up to where the legs of the switch behind it, or a
    /// track crossing it, come too near, or where the track before it ends.
    /// </summary>
    private double ClearBefore(int track, int node, double distance)
    {
        var stretch = new List<int>();
        var length = TrackBefore(track, node, distance, true, stretch);

        var last = stretch[stretch.Count - 1];
        var far = stretch.Count > 1
            ? _map.Other(last, Shared(stretch[stretch.Count - 2], last))
            : _map.Other(track, node);
        var own = new HashSet<int>(stretch);
        own.UnionWith(Ahead(last, far));
        own.UnionWith(Ahead(track, node));

        var (t, to, from, i) = (track, node, distance, 0);
        for (var back = 0.0; back < length; back += STEP, from += STEP)
        {
            while (from > _map.Length(t) && i + 1 < stretch.Count)
            {
                from -= _map.Length(t);
                to = _map.Other(t, to);
                t = stretch[++i];
            }

            var at = PointBefore(t, to, from).At;
            if (Near(at, at.Y, _v.TrainWidth, own)) return back;
        }

        return length;

        int Shared(int a, int b)
        {
            var (start, end) = _map.Ends(a);
            var (first, second) = _map.Ends(b);
            return start == first || start == second ? start : end;
        }
    }

    /// <summary>How much track a signal inside a station needs before it.</summary>
    private double NeededBefore(int track, bool onMain) =>
        !onMain ? _v.LocoLength
        : _map.IsNamedYard(track) || _map.IsPassthrough(track) ? _v.PassthroughLength
        : _v.TrainLength;

    private void Add(Standing signal)
    {
        var key = (signal.Track, signal.To);
        if (!_standing.TryGetValue(key, out var list))
        {
            _standing[key] = list = [];
            _keys.Add(key);
        }

        if (!list.Any(s => Math.Abs(s.D - signal.D) < SAME_SIGNAL)) list.Add(signal);
    }

    private List<Standing> All() => _keys.SelectMany(key => _standing[key]).ToList();

    /// <summary>How far from the middle of its track a signal stands.</summary>
    private double SideOf(bool dwarf) => dwarf ? _v.DwarfSide : _v.MastSide;

    private static (Point3 Mast, Place Place) Beside(Place place, double offset) =>
        (new Point3(place.At.X + place.Dz * offset, place.At.Y, place.At.Z - place.Dx * offset), place);

    /// <summary>
    /// Puts signals before a node, for trains on this track running towards it. The destined spot is the first place, going
    /// back, where the train is clear of other tracks. The signal stands there, or as soon after as it is clear of them too.
    /// Where the track ends first, each way leading to it is followed.
    /// <para>
    /// Outside stations they are masts. Inside them, <paramref name="start" /> is how far before the node to begin, the kind
    /// follows from the mainline, and the track before the signal is checked.
    /// </para>
    /// </summary>
    private void Stand(int first, int node, string rule, bool inside = false, double start = 0, bool forceDwarf = false)
    {
        if (Unsignalled(first)) return;

        var own = Ahead(first, node);
        var seen = new HashSet<(int, int, long, long, long)>();

        void GoBack(int t, int to, double travelled, HashSet<int> path, double? spot, double least)
        {
            static long Round(double x) => (long)Math.Floor(x + 0.5);
            if (!seen.Add((t, to, Round(travelled), Round(least), spot is { } s ? Round(s) : long.MinValue))) return;

            var onPath = new HashSet<int>(path) { t };
            var from = _map.Other(t, to);
            var previous = _map.Touching(from).Where(o => !onPath.Contains(o) && !Unsignalled(o) && _map.CanPass(from, t, o)).ToList();
            // A way back leading on from this track is not a neighbour of it.
            var behind = new HashSet<int>(own);
            behind.UnionWith(onPath);
            behind.UnionWith(Ahead(t, from));
            var end = travelled + _map.Length(t);
            var onMain = _map.Tracks[t].Mainline;
            var dwarf = forceDwarf || (inside && !onMain);
            var offset = SideOf(dwarf);

            // Places it, or gives how far back to look on if the track before it is too short.
            double? Put(double d, string note)
            {
                var (mast, _) = Beside(PointBefore(t, to, d - travelled), offset);
                if (inside)
                {
                    var length = TrackBefore(t, to, d - travelled, true);
                    // Off the mainline the locomotive has to stand clear of the switch or crossing behind it too.
                    if (!onMain) length = ClearBefore(t, to, d - travelled);
                    var needed = NeededBefore(t, onMain);
                    if (length < needed)
                    {
                        if (!onMain) return d + length + STEP;
                        Drop(mast, t, $"{rule}: {length:0} m of mainline track before it, less than {needed:0} m");
                        return null;
                    }
                }

                Add(new Standing
                {
                    Track = t, To = to, D = d - travelled, Dwarf = dwarf, Inside = inside, OnMain = onMain, Rule = rule, Note = note,
                    Origin = (first, node, start),
                });
                return null;
            }

            for (var d = Math.Max(travelled, least); d <= end; d += STEP)
            {
                var (mast, place) = Beside(PointBefore(t, to, d - travelled), offset);
                var trainClear = !Near(place.At, place.At.Y, _v.TrainWidth, behind);
                // Inside stations tracks run side by side: the mast's box must stay out of the room of the train on the next one.
                // Outside them a little overlap is let pass.
                var room = inside ? _v.TrainWidth / 2 + (dwarf ? _v.DwarfWidth : _v.MastWidth) / 2 : offset - 0.2;
                var clear = trainClear && !Near(mast, place.At.Y, room, onPath);
                // Outside stations the destined spot has room for the mast too.
                if (inside ? trainClear : clear) spot ??= d;

                var note = "";
                bool here;
                if (spot is not { } first_)
                {
                    here = d > (inside ? MOVE_REACH : SEARCH_REACH);
                    if (here) note = "no place clear of other tracks";
                }
                else if (clear && d <= first_ + ROOM_REACH) here = true;
                else
                {
                    here = d + STEP > first_ + ROOM_REACH;
                    if (here)
                        note = $"{(dwarf ? "dwarf" : "mast")} has no room beside the track within {ROOM_REACH:0} m of where the train is clear";
                }

                if (!here) continue;

                if (Put(d, note) is not { } further) return;
                // Too little track before it: look again from behind the switch or crossing.
                least = further;
                spot = null;
                d = further - STEP;
                if (further > MOVE_REACH) break;
            }

            if (previous.Count > 0 && end < MOVE_REACH)
            {
                foreach (var o in previous) GoBack(o, from, end, onPath, spot, least);
            }
            else if (!inside) Put(end, "the track ends before a clear place");
            else
            {
                var (mast, _) = Beside(PointBefore(t, to, end - travelled), offset);
                Drop(mast, t, $"{rule}: no place with enough track before it");
            }
        }

        GoBack(first, node, 0, [], null, Math.Max(start, _v.MinJunctionClearance - SwitchAhead(first, node)));
    }

    /// <summary>
    /// How far past a node a train on this track comes to a switch: nothing if the node is one. Infinity if the track ends
    /// first, and the minimal junction clearance or more if the switch is at least that far.
    /// </summary>
    private double SwitchAhead(int track, int node)
    {
        var seen = new HashSet<int> { track };
        var (t, at, distance) = (track, node, 0.0);
        while (_map.Touching(at).Count == 2 && distance < _v.MinJunctionClearance)
        {
            var next = _map.Touching(at).First(o => o != t);
            if (!seen.Add(next)) break;
            distance += _map.Length(next);
            (t, at) = (next, _map.Other(next, at));
        }

        return _map.Touching(at).Count > 2 || distance >= _v.MinJunctionClearance ? distance : double.PositiveInfinity;
    }

    private void Drop(Point3 at, int track, string reason) => _dropped.Add(new SkippedSignal(at, _layout.Tracks[track].Name, reason));

    private void OutsideStations()
    {
        int Post(int t) => _map.Tracks[t].Post;

        for (var node = 0; node < _map.Nodes; node++)
        foreach (var from in _map.Touching(node))
        {
            if (!_map.Tracks[from].OpenLine) continue;
            foreach (var to in _map.Touching(node))
            {
                if (!_map.CanPass(node, from, to)) continue;
                if (Post(to) >= 0 && Post(from) != Post(to)) Stand(from, node, POST_ENTRY);
                if (InStation(to)) Stand(from, node, STATION_ENTRY);
            }
        }

        // Roads of posts.
        var done = new HashSet<int>();
        for (var first = 0; first < _map.Count; first++)
        {
            if (Post(first) < 0 || done.Contains(first)) continue;
            var (tracks, ends) = Road(first, done, t => Post(t) >= 0);
            if (tracks.Sum(_map.Length) < _v.TrainLength) continue;
            foreach (var (t, node) in ends.Where(e => Leads(e.Track, e.Node))) Stand(t, node, POST_ROAD);
        }

        // The checks of the signals outside stations: one with too little track before it is dropped.
        foreach (var key in _keys)
        {
            _standing[key].RemoveAll(s =>
            {
                var inPost = s.Rule == POST_ROAD;
                var needed = inPost ? _v.TrainLength : _v.MinBlockLength;
                var length = TrackBefore(s.Track, s.To, s.D, false);
                if (length >= needed) return false;
                Drop(Beside(PointBefore(s.Track, s.To, s.D), SideOf(s.Dwarf)).Mast, s.Track,
                    $"{s.Rule}: {length:0} m of track before it, less than {(inPost ? "a train" : "a minimal block")} ({needed:0} m)");
                return true;
            });
        }
    }

    /// <summary>Tracks joined end to end, between switches, and for each of its ends the last track and node.</summary>
    private (List<int> Tracks, List<(int Track, int Node)> Ends) Road(int first, HashSet<int> done, Func<int, bool> may)
    {
        var tracks = new List<int> { first };
        var ends = new List<(int, int)>();
        done.Add(first);
        var (a, b) = _map.Ends(first);
        foreach (var start in new[] { a, b })
        {
            var (t, node) = (first, start);
            while (true)
            {
                var next = _map.Touching(node).Where(o => o != t).ToList();
                if (next.Count != 1 || !may(next[0]) || done.Contains(next[0])) break;
                t = next[0];
                tracks.Add(t);
                done.Add(t);
                node = _map.Other(t, node);
            }

            ends.Add((t, node));
        }

        return (tracks, ends);
    }

    /// <summary>
    /// Named yard and passthrough tracks of the mainline. Switches and crossings cut one into segments, and each segment at
    /// least as long as a passthrough track is signalled.
    /// </summary>
    private void Segments()
    {
        bool Passing(int t) => InStation(t) && _map.Tracks[t].Mainline && _map.IsPassthrough(t);

        var segments = new List<((int Track, int Node, double Start) From, (int Track, int Node, double Start) To)>();
        var cut = new HashSet<int>();
        for (var first = 0; first < _map.Count; first++)
        {
            var name = _layout.Tracks[first].Name;
            var named = _map.IsNamedYard(first);
            bool Same(int t) => named ? _layout.Tracks[t].Name == name && InStation(t) && _map.Tracks[t].Mainline : Passing(t);
            if (!(named || _map.IsPassthrough(first)) || !Same(first) || cut.Contains(first)) continue;
            var ends = Road(first, cut, Same).Ends;

            // From one end of the road to the other, each end of a segment with how far it is before the node faced.
            var (t, towards) = ends[0];
            var length = 0.0;
            var open = (Track: t, Node: towards, Start: 0.0);
            while (true)
            {
                var ahead = _map.Other(t, towards);
                var at = 0.0;
                foreach (var c in CrossingsBefore(t, towards).OrderBy(c => c))
                {
                    Segment(open, (t, ahead, _map.Length(t) - c), length + c - at);
                    open = (t, towards, c);
                    length = 0;
                    at = c;
                }

                length += _map.Length(t) - at;
                var next = _map.Touching(ahead).Where(o => o != t).ToList();
                if (next.Count != 1 || !Same(next[0])) break;
                t = next[0];
                towards = ahead;
            }

            Segment(open, (t, _map.Other(t, towards), 0.0), length);
        }

        foreach (var (from, to) in segments)
        {
            foreach (var (t, node, start) in new[] { from, to })
            {
                if (Leads(t, node) || start > 0) Stand(t, node, PASSTHROUGH, inside: true, start: start);
            }
        }

        void Segment((int, int, double) from, (int, int, double) to, double length)
        {
            if (length >= _v.PassthroughLength) segments.Add((from, to));
        }
    }

    /// <summary>Whether the way from a switch along one of its tracks gets to the open line before any other switch.</summary>
    private bool ToOpenLine(int t, int node)
    {
        var seen = new HashSet<int>();
        while (!seen.Contains(t))
        {
            if (!InStation(t)) return _map.Tracks[t].OpenLine;
            seen.Add(t);
            node = _map.Other(t, node);
            var next = _map.Touching(node).Where(o => o != t).ToList();
            if (next.Count != 1) return false;
            t = next[0];
        }

        return false;
    }

    private void SwitchesAndExits()
    {
        for (var node = 0; node < _map.Nodes; node++)
        {
            var isSwitch = _map.Touching(node).Count > 2;
            foreach (var from in _map.Touching(node))
            {
                if (!InStation(from)) continue;
                var main = _map.Tracks[from].Mainline;
                // A station's entry switches have the entry signals, and yard switches get none.
                if (main && (!isSwitch || _map.Touching(node).Any(t => ToOpenLine(t, node)) || _map.IsYardSwitch(node))) continue;
                if (!_map.Touching(node).Any(to => _map.CanPass(node, from, to) && _map.Tracks[to].Mainline)) continue;
                Stand(from, node, main ? MAINLINE_SWITCH : EXIT, inside: true);
            }
        }
    }

    /// <summary>Rail crossings of stations, on both tracks and from both sides.</summary>
    private void RailCrossings()
    {
        foreach (var group in _map.Crossings)
        {
            var t = group.Key;
            if (!InStation(t)) continue;
            foreach (var c in group)
            {
                Stand(t, _map.Ends(t).B, CROSSING, inside: true, start: _map.Length(t) - c.Distance);
                Stand(t, _map.Ends(t).A, CROSSING, inside: true, start: c.Distance);
            }
        }
    }

    /// <summary>The signals for the same direction that a train comes to next, with the distance and the top speed on the way.</summary>
    private List<(Standing? Other, double Apart, int Speed)> NextSignals(Standing from, double reach)
    {
        var found = new List<(Standing?, double, int)>();
        var ownList = _standing[(from.Track, from.To)].Where(s => s.D < from.D - SAME_SIGNAL).ToList();
        if (ownList.Count > 0)
        {
            var other = Farthest(ownList);
            found.Add((other, from.D - other.D, _layout.Tracks[from.Track].Speed));
            return found;
        }

        void Follow(int t, int at, double travelled, int speed, HashSet<int> seen)
        {
            foreach (var next in _map.Touching(at))
            {
                if (seen.Contains(next) || !_map.CanPass(at, t, next)) continue;
                var to = _map.Other(next, at);
                var total = travelled + _map.Length(next);
                var top = Math.Max(speed, _layout.Tracks[next].Speed);
                if (_standing.TryGetValue((next, to), out var list) && list.Count > 0)
                {
                    var other = Farthest(list);
                    found.Add((other, total - other.D, top));
                }
                else if (total < reach) Follow(next, to, total, top, [.. seen, next]);
                else found.Add((null, total, top));
            }
        }

        Follow(from.Track, from.To, from.D, _layout.Tracks[from.Track].Speed, [from.Track]);
        return found;

        static Standing Farthest(List<Standing> list) => list.Aggregate((a, b) => a.D > b.D ? a : b);
    }

    /// <summary>Whether every way back from a signal ends without getting to the open line.</summary>
    private bool DeadEndBehind(Standing signal)
    {
        var seen = new HashSet<(int, int)>();

        bool ReachesLine(int t, int node)
        {
            if (_map.Tracks[t].OpenLine) return true;
            seen.Add((t, node));
            var back = _map.Other(t, node);
            return _map.Touching(back).Any(o => _map.CanPass(back, t, o) && !seen.Contains((o, back)) && ReachesLine(o, back));
        }

        return !ReachesLine(signal.Track, signal.To);
    }

    /// <summary>
    /// A mainline mast without room is a dwarf where the track behind it leads to a dead end, or where trains run no faster than
    /// medium speed up to the next signal.
    /// </summary>
    private void SlowToDwarf()
    {
        var slow = All().Where(s => s.Inside && s.OnMain && s.Note.Length > 0
                                    && (DeadEndBehind(s) || NextSignals(s, MOVE_REACH).All(n => n.Speed <= MEDIUM_SPEED)))
                        .ToList();
        foreach (var s in slow)
        {
            _standing[(s.Track, s.To)].Remove(s);
            var (first, node, start) = s.Origin;
            Stand(first, node, s.Rule, inside: true, start: start, forceDwarf: true);
        }
    }

    /// <summary>
    /// Two ways of finding places can put two signals for one direction side by side. The one outside stations stays, or else the
    /// first a train comes to, which is the farther one from the switch.
    /// </summary>
    private void Doubles()
    {
        foreach (var s in All())
        {
            if (!_standing[(s.Track, s.To)].Contains(s)) continue;
            foreach (var (other, apart, _) in NextSignals(s, DOUBLE_REACH))
            {
                if (other == null || apart >= DOUBLE_REACH) continue;
                if (s.Inside && !other.Inside)
                {
                    _standing[(s.Track, s.To)].Remove(s);
                    break;
                }

                if (other.Inside) _standing[(other.Track, other.To)].Remove(other);
            }
        }
    }

    /// <summary>
    /// A signal with another one for the same direction behind it on the track, within the length its own check looks at, is
    /// dropped for that one. Those farther back are settled first, so that a dropped signal drops no other.
    /// </summary>
    private void BehindOnTrack()
    {
        var settled = new HashSet<Standing>();

        void Settle(Standing s)
        {
            if (!settled.Add(s)) return;
            foreach (var (other, _) in Behind(s)) Settle(other);
            // The length this signal's check looks at.
            var reach = s.Inside ? NeededBefore(s.Track, s.OnMain)
                : s.Rule == POST_ROAD ? _v.TrainLength : _v.MinBlockLength;
            if (!Behind(s).Any(n => n.Apart <= reach)) return;

            _standing[(s.Track, s.To)].Remove(s);
            Drop(Beside(PointBefore(s.Track, s.To, s.D), SideOf(s.Dwarf)).Mast, s.Track,
                $"{s.Rule}: another signal for the same direction stands behind it on the track");
        }

        foreach (var s in All()) Settle(s);
    }

    /// <summary>
    /// The signals for the same direction behind this one on its track, up to the previous switch. Rail crossings do not end the
    /// track here.
    /// </summary>
    private List<(Standing Other, double Apart)> Behind(Standing signal)
    {
        var stretch = new List<int>();
        TrackBefore(signal.Track, signal.To, signal.D, false, stretch);

        var found = new List<(Standing, double)>();
        var (to, from, travelled) = (signal.To, signal.D, 0.0);
        for (var i = 0; i < stretch.Count; i++)
        {
            var t = stretch[i];
            if (i > 0)
            {
                // Going back, a track is run towards the node it shares with the one before.
                to = _map.Other(stretch[i - 1], to);
                from = 0;
            }

            if (_standing.TryGetValue((t, to), out var list))
            {
                foreach (var other in list)
                    if (other != signal && other.D >= from) found.Add((other, travelled + other.D - from));
            }

            travelled += _map.Length(t) - from;
        }

        return found;
    }

    private static List<SkippedSignal> Once(List<SkippedSignal> list)
    {
        // Several ways back can end at the same place.
        var places = new Dictionary<(string, long, long), SkippedSignal>();
        foreach (var x in list) places[(x.Reason, (long)Math.Round(x.At.X), (long)Math.Round(x.At.Z))] = x;
        return places.Values.ToList();
    }

    /// <summary>Gives every signal the switch its trains come to, and what DV Signals needs to know of it.</summary>
    private List<PlannedSignal> Signals()
    {
        var sides = All().Select(s => (Signal: s, Side: NextSwitch(s))).ToList();
        // Of several before one switch, the nearest to it is the switch's signal.
        var nearest = sides.Where(x => x.Side.Switch >= 0)
                           .GroupBy(x => (x.Side.Switch, x.Side.Port))
                           .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Side.Distance).First().Signal);
        var signalled = new HashSet<(int, int)>(nearest.Keys);

        var planned = new List<PlannedSignal>();
        foreach (var (s, side) in sides)
        {
            var (first, _, _) = s.Origin;
            var governs = _layout.Tracks[first].Name.StartsWith("[track", StringComparison.Ordinal)
                ? _layout.Tracks[s.Track].Name
                : _layout.Tracks[first].Name;
            var place = PointBefore(s.Track, s.To, s.D);
            var points = _layout.Tracks[s.Track].Points;
            var point = 0;
            for (var i = 1; i < points.Length; i++)
                if (TrackLayout.Distance(points[i], place.At) < TrackLayout.Distance(points[point], place.At)) point = i;

            var routes = side.Switch >= 0 && HasDivergingRoute(side.Switch, side.Port, signalled) ? 2 : 1;
            planned.Add(new PlannedSignal(side.Switch, side.Port, s.Track, point, _map.Ends(s.Track).A == s.To, s.Dwarf, routes,
                governs, s.Rule, s.Note, s.Note.Length > 0)
            {
                Crossed = side.Between,
                Offset = SideOf(s.Dwarf),
                Advance = side.Switch >= 0 && !ReferenceEquals(nearest[(side.Switch, side.Port)], s),
            });
        }

        return planned.OrderBy(s => s.Switch).ThenBy(s => s.Port).ToList();
    }

    /// <summary>
    /// Follows the track on from a signal to the first switch. Gives the side of it the train arrives at, how far that is, and the
    /// tracks that a train there can meet on the way without the switch's block seeing them.
    /// </summary>
    private (int Switch, int Port, double Distance, int[] Between) NextSwitch(Standing s)
    {
        var between = new HashSet<int>();
        var way = new HashSet<int>();
        var (track, forward) = (s.Track, _map.Ends(s.Track).B == s.To);
        var ahead = s.D;
        var distance = 0.0;

        while (way.Add(track))
        {
            var to = _map.End(track, !forward);
            foreach (var c in _map.Crossings[track])
            {
                var before = _map.Ends(track).A == to ? c.Distance : _map.Length(track) - c.Distance;
                if (before < ahead) between.Add(c.Other);
            }

            distance += ahead;
            var next = forward ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
            if (next.Switch >= 0) return (next.Switch, next.Port, distance, Between());
            if (next.Track < 0) break;

            // The signal's own track is where its train waits, so it is never guarded.
            if (track != s.Track) between.Add(track);
            (track, forward) = (next.Track, next.TrackStart);
            ahead = _map.Length(track);
        }

        return (-1, 0, distance, Between());

        int[] Between() => between.Where(t => t != s.Track).ToArray();
    }

    /// <summary>Whether some route from here runs over the diverging leg of a switch before the next signal.</summary>
    private bool HasDivergingRoute(int switchIndex, int port, HashSet<(int, int)> signalled)
    {
        var open = new Stack<(int Switch, int Port)>([(switchIndex, port)]);
        var visited = new HashSet<(int, int)>();

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            var current = _layout.Switches[at.Switch];
            for (var exit = 0; exit < current.Ports.Length; exit++)
            {
                // Trains pass a switch between the single track and one leg.
                if ((at.Port == 0) == (exit == 0)) continue;

                var (next, spur) = Walk(current.Ports[exit].Track, current.Ports[exit].Start);
                // A route into a spur only ever shows stop.
                if (spur) continue;

                var leg = at.Port == 0 ? exit : at.Port;
                if (leg != current.Through) return true;
                if (next.Switch >= 0 && !signalled.Contains((next.Switch, next.Port))) open.Push((next.Switch, next.Port));
            }
        }

        return false;
    }

    /// <summary>
    /// Follows the track away from a switch until the next switch or the end of the line, and tells whether the longest track on
    /// the way, not counting the pieces inside switches, is a spur.
    /// </summary>
    private (Connection Next, bool Spur) Walk(int track, bool fromStart)
    {
        var visited = new HashSet<int>();
        var longest = -1.0;
        var spur = false;

        while (visited.Add(track))
        {
            var current = _layout.Tracks[track];
            var length = current.Name.StartsWith("[track", StringComparison.Ordinal) ? 0.0 : _map.Length(track);
            if (length > longest) (longest, spur) = (length, _map.IsSpur(track));

            var next = fromStart ? current.End : current.Start;
            if (next.Switch >= 0 || next.Track < 0) return (next, spur);
            (track, fromStart) = (next.Track, next.TrackStart);
        }

        return (Connection.DeadEnd, spur);
    }
}
