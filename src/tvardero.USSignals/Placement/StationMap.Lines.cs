namespace tvardero.USSignals.Placement;

internal sealed partial class StationMap
{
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
                else if (Road(t) < Variables.MinBlockLength)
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
}
