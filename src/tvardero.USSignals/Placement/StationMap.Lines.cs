namespace tvardero.USSignals.Placement;

internal sealed partial class StationMap
{
    /// <summary>A curve tighter than this is driven slower.</summary>
    private const double TIGHT_RADIUS = 170.0;

    /// <summary>How much longer a metre of tight curve takes: 90 km/h against 40.</summary>
    private const double TIGHT_COST = 90.0 / 40.0;

    /// <summary>Stretch of one limit on a track, in metres from the track's start.</summary>
    private readonly record struct Covered(double From, double To, int Source);

    /// <summary>Where a limit ends inside a track.</summary>
    private readonly record struct LimitEnd(int Track, int NextNode, double Rest, int Source, HashSet<string> Stations, bool Forward);

    /// <summary>
    /// Grows every station's shunting limit out from its outermost switches, and gives the plain roads that run from one limit of
    /// a station to another of the same station.
    /// </summary>
    private Dictionary<int, string> RoadsBetweenLimits(HashSet<int> stationTracks, Dictionary<int, string> names, HashSet<int> spurs)
    {
        bool Walkable(int t) => !stationTracks.Contains(t) && !_parsed[t].Turntable && !spurs.Contains(t)
                                && !(_parsed[t].Yard && _parsed[t].Name == "Abandoned");

        var sources = new Dictionary<int, HashSet<string>>();
        foreach (var t in stationTracks)
        {
            foreach (var node in new[] { _ends[t].A, _ends[t].B })
            {
                if (!_touching[node].Any(Walkable)) continue;
                if (!sources.TryGetValue(node, out var set)) sources[node] = set = [];
                if (names.TryGetValue(t, out var name)) set.Add(name);
            }
        }

        var coverage = new Dictionary<int, Dictionary<string, List<Covered>>>();
        var ends = new List<LimitEnd>();

        foreach (var pair in sources)
        {
            var (source, own) = (pair.Key, pair.Value);

            // Distance from the station, so the limit only grows away from it.
            var distance = Distances(Walkable, [source], double.MaxValue);
            var others = sources.Where(o => o.Key != source && !o.Value.Overlaps(own)).Select(o => o.Key).ToList();
            var other = Distances(Walkable, others, SHUNTING_LIMIT * 2);

            var best = new Dictionary<int, double>();
            var queue = new List<(int Node, double Left, int From)> { (source, SHUNTING_LIMIT, -1) };
            for (var i = 0; i < queue.Count; i++)
            {
                var (node, left, from) = queue[i];
                if (best.TryGetValue(node, out var known) && known >= left) continue;
                best[node] = left;

                var throughSwitch = from >= 0 && IsJunction(from) && _touching[node].Any(o => o != from && IsJunction(o));
                foreach (var track in _touching[node])
                {
                    if (!Walkable(track) || (throughSwitch && IsJunction(track))) continue;
                    var to = Other(track, node);
                    if (Get(distance, to) <= Get(distance, node)) continue;

                    var length = _length[track];
                    var leftHere = left;
                    var walked = SHUNTING_LIMIT - left;
                    var (here, there) = (Get(other, node), Get(other, to));
                    if (here < double.MaxValue || there < double.MaxValue)
                    {
                        if (walked >= here) continue;
                        var middle = (there + length - walked) / 2;
                        if (middle < Math.Min(left, length)) leftHere = Math.Max(middle, 0);
                        if (leftHere <= 0) continue;
                    }

                    var forward = _ends[track].A == node;
                    var covered = Math.Min(leftHere, length);
                    if (!coverage.TryGetValue(track, out var byStation)) coverage[track] = byStation = [];
                    foreach (var station in own)
                    {
                        if (!byStation.TryGetValue(station, out var list)) byStation[station] = list = [];
                        list.Add(forward ? new Covered(0, covered, source) : new Covered(length - covered, length, source));
                    }

                    if (leftHere <= length) ends.Add(new LimitEnd(track, to, length - leftHere, source, own, forward));
                    else queue.Add((to, leftHere - length, track));
                }
            }
        }

        var roads = new Dictionary<int, string>();
        foreach (var end in ends)
        {
            var walked = new List<int>();
            var travelled = 0.0;
            var (track, entered, node) = (end.Track, -1, end.NextNode);

            while (true)
            {
                var left = BALLOON_SEARCH - travelled;
                var length = _length[track];
                var (from, to) = walked.Count == 0
                    ? end.Forward
                        ? (length - end.Rest, Math.Min(length, length - end.Rest + left))
                        : (Math.Max(0, end.Rest - left), end.Rest)
                    : _ends[track].A == entered
                        ? (0.0, Math.Min(length, left))
                        : (Math.Max(0, length - left), length);
                walked.Add(track);

                var hit = coverage.TryGetValue(track, out var byStation)
                    ? end.Stations.FirstOrDefault(s => byStation.TryGetValue(s, out var list)
                        && list.Any(c => c.Source != end.Source && c.From <= to + 0.01 && from <= c.To + 0.01))
                    : null;
                if (hit != null)
                {
                    foreach (var t in walked) roads[t] = hit;
                    break;
                }

                travelled += to - from;
                if (travelled >= BALLOON_SEARCH) break;

                var next = _touching[node].Where(o => o != track && Walkable(o)).ToList();
                if (next.Count != 1 || IsJunction(next[0]) || _touching[node].Any(IsJunction)) break;
                entered = node;
                track = next[0];
                node = Other(track, node);
            }
        }

        return roads;
    }

    private static double Get(Dictionary<int, double> distances, int node) =>
        distances.TryGetValue(node, out var distance) ? distance : double.MaxValue;

    private Dictionary<int, double> Distances(Func<int, bool> walkable, List<int> from, double cut)
    {
        var distances = from.ToDictionary(n => n, _ => 0.0);
        var open = new SortedSet<(double Distance, int Node)>(from.Select(n => (0.0, n)));
        while (open.Count > 0)
        {
            var (distance, node) = open.Min;
            open.Remove(open.Min);
            if (distance >= cut) continue;

            foreach (var t in _touching[node])
            {
                if (!walkable(t)) continue;
                var to = Other(t, node);
                var total = distance + _length[t];
                if (distances.TryGetValue(to, out var known) && known <= total) continue;
                distances[to] = total;
                open.Add((total, to));
            }
        }

        return distances;
    }

    /// <summary>
    /// Posts: switches on the open line, grown over the roads that cannot fit a full block and the switches between them.
    /// </summary>
    private void FindPosts()
    {
        bool Unused(int t) => Tracks[t].Category == TrackCategory.Mainline && !_parsed[t].Turntable && !_parsed[t].Yard;

        // The length of the plain track between two switches that a track is part of.
        double Road(int track)
        {
            var seen = new HashSet<int> { track };
            var total = _length[track];
            foreach (var node in new[] { _ends[track].A, _ends[track].B })
            {
                var run = PlainRun(track, node, seen.Contains, t => !seen.Contains(t));
                seen.UnionWith(run);
                total += run.Sum(t => _length[t]);
            }

            return total;
        }

        var posts = new HashSet<int>();
        var queue = new Queue<int>();

        void Add(IEnumerable<int> tracks)
        {
            foreach (var t in tracks)
            {
                if (!posts.Add(t)) continue;
                queue.Enqueue(_ends[t].A);
                queue.Enqueue(_ends[t].B);
            }
        }

        foreach (var sw in _switches)
        {
            if (sw.Tracks.All(Unused)) Add(sw.Tracks);
        }

        var visited = new HashSet<int>();
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (!visited.Add(node)) continue;

            foreach (var t in _touching[node])
            {
                if (posts.Contains(t) || !Unused(t)) continue;
                if (_switchOf[t] is { } sw)
                {
                    if (sw.Tracks.All(Unused)) Add(sw.Tracks);
                }
                else if (Road(t) < MIN_BLOCK_LENGTH)
                {
                    Add([t]);
                }
            }
        }

        // A track with both ends on the same post only loops around it.
        var parent = Enumerable.Range(0, _touching.Length).ToArray();

        int Root(int n)
        {
            while (parent[n] != n) n = parent[n] = parent[parent[n]];
            return n;
        }

        foreach (var t in posts) parent[Root(_ends[t].A)] = Root(_ends[t].B);

        var added = true;
        while (added)
        {
            added = false;
            for (var t = 0; t < _count; t++)
            {
                var (a, b) = _ends[t];
                if (posts.Contains(t) || !Unused(t) || Root(a) != Root(b)) continue;
                if (TouchesAny(a, posts, [t]) && TouchesAny(b, posts, [t])) added = posts.Add(t);
            }
        }

        // Loose ends are given up.
        bool Removable(int t) => posts.Contains(t) && !IsJunction(t);
        var unclaim = new HashSet<int>();
        foreach (var start in posts.Where(Removable))
        {
            foreach (var key in new[] { _ends[start].A, _ends[start].B })
            {
                if (TouchesAny(key, posts, [start])) continue;
                var (current, next) = (start, Other(start, key));
                unclaim.Add(current);
                while (true)
                {
                    var others = _touching[next].Where(o => o != current && posts.Contains(o)).ToList();
                    if (others.Count != 1 || !Removable(others[0]) || !unclaim.Add(others[0])) break;
                    current = others[0];
                    next = Other(current, next);
                }
            }
        }

        posts.ExceptWith(unclaim);

        var number = 0;
        foreach (var first in posts.OrderBy(t => t))
        {
            if (Tracks[first].Post >= 0) continue;

            var open = new Stack<int>([first]);
            while (open.Count > 0)
            {
                var t = open.Pop();
                if (Tracks[t].Post >= 0) continue;
                Tracks[t].Post = number;
                Tracks[t].Category = TrackCategory.Post;
                foreach (var o in _touching[_ends[t].A].Concat(_touching[_ends[t].B]))
                {
                    if (posts.Contains(o)) open.Push(o);
                }
            }

            number++;
        }
    }

    /// <summary>A "--" track shorter than this is a piece of a ladder, not a passthrough track.</summary>
    public const double THROUGH_LENGTH = 100.0;

    /// <summary>
    /// The mainline is the open line, and inside each station the fastest ways from its passenger platforms and its passthrough
    /// tracks to every line that leaves it. A passthrough track is one the game names "--" with such a way from both its ends. A
    /// station with neither has instead the fastest way from every line that enters it to each neighbouring station that can be
    /// reached through it. Trains do not reverse on these ways.
    /// </summary>
    /// <param name="given">Passenger platforms besides those the game names.</param>
    private void FindMainline(HashSet<int> given)
    {
        foreach (var info in Tracks) info.Mainline = info.OpenLine;

        var toeTracks = new HashSet<(int Node, int Track)>(
            _layout.Switches.Select(sw => (End(sw.Ports[0].Track, sw.Ports[0].Start), sw.Ports[0].Track)));
        var switchNodes = new HashSet<int>(toeTracks.Select(x => x.Node));

        // Trains pass a switch between the single track and one leg.
        bool CanPass(int node, int from, int to) =>
            from != to && (!switchNodes.Contains(node) || toeTracks.Contains((node, from)) != toeTracks.Contains((node, to)));

        var cost = Enumerable.Range(0, _count).Select(Cost).ToArray();
        var stations = Tracks.Where(t => t.InStation && t.Station != null).Select(t => t.Station!).Distinct().ToList();

        foreach (var station in stations)
        {
            bool Inside(int t) => Tracks[t].InStation && Tracks[t].Station == station;

            // A way in: the point where open line meets the station, and the station track it leads onto.
            var entries = new List<(int Node, int Line, int First, HashSet<string> Neighbours)>();
            for (var first = 0; first < _count; first++)
            {
                if (!Inside(first)) continue;
                foreach (var node in new[] { _ends[first].A, _ends[first].B })
                {
                    foreach (var line in _touching[node])
                    {
                        if (!Tracks[line].OpenLine || !CanPass(node, line, first)) continue;
                        entries.Add((node, line, first, Neighbours(line, Other(line, node), station, CanPass)));
                    }
                }
            }

            // Cheapest first, from the states given, with the way to each.
            (List<(int Track, int Node)> Reached, Dictionary<(int Track, int Node), (int Track, int Node)?> Previous) Search(int track, int node)
            {
                // A state is a track and the end it is left by.
                var previous = new Dictionary<(int Track, int Node), (int Track, int Node)?>();
                var best = new Dictionary<(int Track, int Node), double>();
                var open = new SortedSet<(double Cost, int Track, int Node)>();
                var reached = new List<(int Track, int Node)>();

                void Offer(int track, int node, double total, (int, int)? from)
                {
                    if (best.TryGetValue((track, node), out var known) && known <= total) return;
                    best[(track, node)] = total;
                    previous[(track, node)] = from;
                    open.Add((total, track, node));
                }

                Offer(track, node, cost[track], null);
                while (open.Count > 0)
                {
                    var (total, on, at) = open.Min;
                    open.Remove(open.Min);
                    if (total > best[(on, at)]) continue;
                    reached.Add((on, at));

                    foreach (var next in _touching[at])
                    {
                        if (Inside(next) && CanPass(at, on, next)) Offer(next, Other(next, at), total + cost[next], (on, at));
                    }
                }

                return (reached, previous);
            }

            void Mark((int Track, int Node) state, Dictionary<(int Track, int Node), (int Track, int Node)?> previous)
            {
                (int Track, int Node)? at = state;
                while (at is { } here)
                {
                    Tracks[here.Track].Mainline = true;
                    at = previous[here];
                }
            }

            bool Leaves((int Track, int Node) state, (int Node, int Line, int First) exit) =>
                exit.Node == state.Node && exit.First == state.Track && CanPass(state.Node, state.Track, exit.Line);

            var seeded = false;
            foreach (var seed in All(Inside))
            {
                var platform = _parsed[seed].Usage == "LP" || given.Contains(seed);
                var passthrough = _layout.Tracks[seed].Name.Contains("[--]") && TrackLayout.Length(_layout.Tracks[seed]) >= THROUGH_LENGTH;
                if (!platform && !passthrough) continue;

                var ways = new[] { _ends[seed].A, _ends[seed].B }.Select(node => Search(seed, node)).ToArray();
                // A track with a way out from one end only is no way through.
                if (!platform && !ways.All(way => way.Reached.Any(state => entries.Any(e => Leaves(state, (e.Node, e.Line, e.First)))))) continue;

                foreach (var exit in entries)
                {
                    foreach (var (reached, previous) in ways)
                    {
                        var at = reached.FindIndex(state => Leaves(state, (exit.Node, exit.Line, exit.First)));
                        if (at < 0) continue;
                        Mark(reached[at], previous);
                        seeded = true;
                    }
                }
            }

            if (seeded) continue;

            foreach (var entry in entries)
            {
                var (reached, previous) = Search(entry.First, Other(entry.First, entry.Node));

                // The states were reached cheapest first, so the first one that leads somewhere is the fastest way there.
                var served = new HashSet<string>();
                foreach (var state in reached)
                {
                    foreach (var exit in entries)
                    {
                        if (exit.Node == entry.Node || !Leaves(state, (exit.Node, exit.Line, exit.First))) continue;
                        var fresh = exit.Neighbours.Where(n => !served.Contains(n)).ToList();
                        if (fresh.Count == 0) continue;
                        served.UnionWith(fresh);
                        Mark(state, previous);
                    }
                }
            }
        }
    }

    /// <summary>The stations a train reaches first when it leaves <paramref name="station" /> along this line.</summary>
    private HashSet<string> Neighbours(int line, int node, string station, Func<int, int, int, bool> canPass)
    {
        var found = new HashSet<string>();
        var visited = new HashSet<(int, int)>();
        var open = new Stack<(int Track, int Node)>([(line, node)]);
        while (open.Count > 0)
        {
            var (track, at) = open.Pop();
            if (!visited.Add((track, at))) continue;

            foreach (var next in _touching[at])
            {
                if (!canPass(at, track, next)) continue;
                if (Tracks[next].OpenLine) open.Push((next, Other(next, at)));
                else if (Tracks[next].InStation && Tracks[next].Station is { } other && other != station) found.Add(other);
            }
        }

        return found;
    }

    /// <summary>The length of a track, with its tight curves counted as longer.</summary>
    private double Cost(int track)
    {
        var points = _layout.Tracks[track].Points;
        var total = 0.0;
        var last = 0;
        for (var i = 1; i < points.Length; i++)
        {
            var length = TrackLayout.Distance(points[last], points[i]);
            if (length < 10.0 && i < points.Length - 1) continue;

            // The circle through both ends of the stretch and the point halfway.
            var middle = points[(last + i) / 2];
            var (ax, az) = (middle.X - points[last].X, middle.Z - points[last].Z);
            var (bx, bz) = (points[i].X - points[last].X, points[i].Z - points[last].Z);
            var cross = Math.Abs(ax * bz - az * bx);
            var sides = Math.Sqrt((ax * ax + az * az) * (bx * bx + bz * bz)
                                  * ((bx - ax) * (bx - ax) + (bz - az) * (bz - az)));
            var tight = cross > 1e-6 && sides / (2 * cross) < TIGHT_RADIUS;
            total += tight ? length * TIGHT_COST : length;
            last = i;
        }

        return total;
    }
}
