using System.Text.RegularExpressions;

namespace tvardero.USSignals.Placement;

internal enum TrackCategory
{
    Mainline,
    Post,
    Spur,
    Station,
    Yard,
    ExtraYard,
    Service,
    Abandoned,
}

/// <summary>What one track belongs to.</summary>
internal sealed class TrackInfo
{
    public TrackCategory Category = TrackCategory.Mainline;

    /// <summary>The station, such as "HB". Null on the open line, and where it cannot be known.</summary>
    public string? Station;

    /// <summary>The yard within the station, such as "B".</summary>
    public string? Yard;

    /// <summary>The number of the post the track is part of, or -1.</summary>
    public int Post = -1;

    /// <summary>The open line, or the way through a station and to its passenger platforms.</summary>
    public bool Mainline;

    public bool InStation => Category is TrackCategory.Station or TrackCategory.Yard or TrackCategory.ExtraYard or TrackCategory.Service;

    public bool OpenLine => Category is TrackCategory.Mainline or TrackCategory.Post;
}

/// <summary>
/// Sorts every track into stations, posts, spurs and the mainline. The categories, shunting limits and posts follow
/// js/stationmap.js of the community map fork (docs/wiki/Track-categories.md there). There are no signal circuits here, so a post
/// measures a road by its whole plain track.
/// <para>
/// This is the one place that keeps what is known about the railway. It is built once for a loaded world, and placement, signs,
/// the dump and the patches all read it.
/// </para>
/// </summary>
internal sealed partial class StationMap
{
    private const double MAX_GROW_LENGTH = 600.0;
    private const double MAX_YARD_SWITCH_TRAVEL = 200.0;
    private const int MAX_YARD_SWITCH_DEPTH = 3;
    private const double MAX_STATION_JOIN_LENGTH = 600.0;
    private const double SHUNTING_LIMIT = 300.0;
    private const double BALLOON_SEARCH = 600.0;
    private const int MAX_LIMIT_ROUNDS = 20;

    /// <summary>A service point this near a track is on it.</summary>
    private const double SERVICE_POINT_REACH = 2.0;

    /// <summary>
    /// Shunting limits and balloon track detection, which turn plain roads between two limits of one station into station tracks,
    /// are off on trial, as on the community map fork.
    /// </summary>
    private static readonly bool BalloonTracks = false;

    private static readonly Regex YardName = new(@"\[(#)\]|\[(Y)\][_-]\[(.*?)\][_-]\[((.*?)[_-](.*?)[_-](.*?)|.*)\]");

    public readonly TrackInfo[] Tracks;

    /// <summary>The railway the map is of.</summary>
    public readonly TrackLayout Layout;

    /// <summary>The distances and counts the map was sorted with, and placement goes by.</summary>
    public readonly SignalPlacementVariables Variables;

    private readonly int _count;
    private readonly (int A, int B)[] _ends;
    private readonly List<int>[] _touching;
    private readonly double[] _length;
    private readonly Parsed[] _parsed;
    private readonly List<Points> _switches = [];
    private readonly Points?[] _switchOf;

    /// <summary>Tracks with a service point on them.</summary>
    private readonly HashSet<int> _serviceTracks = [];

    private readonly record struct Parsed(bool Yard, string? Station, string? Designation, string? Name, string? Usage, bool Turntable);

    /// <summary>A switch: its two tracks, the point they share and their far ends.</summary>
    private sealed class Points(int toe, int[] tracks, int[] heels)
    {
        public readonly int Toe = toe;
        public readonly int[] Tracks = tracks;
        public readonly int[] Heels = heels;

        public IEnumerable<int> Ends => new[] { Toe }.Concat(Heels);
    }

    private StationMap(TrackLayout layout, SignalPlacementVariables variables)
    {
        Layout = layout;
        Variables = variables;
        _count = layout.Tracks.Count;
        _ends = BuildNodes(out var nodes);
        _touching = new List<int>[nodes];
        for (var n = 0; n < nodes; n++) _touching[n] = [];
        for (var t = 0; t < _count; t++)
        {
            _touching[_ends[t].A].Add(t);
            if (_ends[t].B != _ends[t].A) _touching[_ends[t].B].Add(t);
        }

        _length = layout.Tracks.Select(TrackLayout.Length).ToArray();
        _parsed = layout.Tracks.Select(t => Parse(t.Name)).ToArray();
        Tracks = Enumerable.Range(0, _count).Select(_ => new TrackInfo()).ToArray();

        _switchOf = new Points?[_count];
        foreach (var sw in layout.Switches)
        {
            var legs = sw.Ports.Skip(1).Select(p => p.Track).ToArray();
            if (legs.Any(t => _switchOf[t] != null)) continue;

            var toe = End(sw.Ports[1].Track, sw.Ports[1].Start);
            var added = new Points(toe, legs, sw.Ports.Skip(1).Select(p => End(p.Track, !p.Start)).ToArray());
            _switches.Add(added);
            foreach (var t in legs) _switchOf[t] = added;
        }
    }

    /// <param name="layout">The railway.</param>
    /// <param name="variables">The distances and counts to go by.</param>
    /// <param name="platforms">
    /// Further passenger platforms, separated by ";": track ids such as "HB-F1LP", or places "x,y,z" next to a track.
    /// </param>
    /// <param name="servicePoints">Where there is a repair, diesel or charger point. A track with one is a service track.</param>
    public static StationMap Build(TrackLayout layout, SignalPlacementVariables variables, string platforms = "",
                                   IEnumerable<Point3>? servicePoints = null)
    {
        var map = new StationMap(layout, variables);
        map.FindPlatforms(platforms);
        foreach (var at in servicePoints ?? []) map._serviceTracks.Add(map.TrackAt(at));
        map.Categorise();
        map.FindPosts();
        map.FindMainline();
        map.Crossings = Placement.Crossings.Find(layout).ToLookup(c => c.Track);
        map.StationsWithYards = new HashSet<string>(map.Tracks.Where(t => t.Category is TrackCategory.Yard or TrackCategory.ExtraYard && t.Station != null)
                                                       .Select(t => t.Station!));
        return map;
    }

    /// <summary>Gives the two ends of every track the number of the point where they are.</summary>
    private (int, int)[] BuildNodes(out int count)
    {
        var parent = Enumerable.Range(0, _count * 2).ToArray();

        int Root(int i)
        {
            while (parent[i] != i) i = parent[i] = parent[parent[i]];
            return i;
        }

        void Join(int a, int b) => parent[Root(a)] = Root(b);
        static int Id(int track, bool start) => track * 2 + (start ? 0 : 1);

        foreach (var sw in Layout.Switches)
        {
            foreach (var port in sw.Ports) Join(Id(port.Track, port.Start), Id(sw.Ports[0].Track, sw.Ports[0].Start));
        }

        for (var t = 0; t < _count; t++)
        {
            foreach (var (connection, start) in new[] { (Layout.Tracks[t].Start, true), (Layout.Tracks[t].End, false) })
            {
                if (connection.Track >= 0) Join(Id(t, start), Id(connection.Track, connection.TrackStart));
            }
        }

        var numbers = new Dictionary<int, int>();
        var ends = new (int, int)[_count];
        for (var t = 0; t < _count; t++) ends[t] = (Number(Id(t, true)), Number(Id(t, false)));
        count = numbers.Count;
        return ends;

        int Number(int id)
        {
            var root = Root(id);
            if (!numbers.TryGetValue(root, out var number)) numbers[root] = number = numbers.Count;
            return number;
        }
    }

    private static Parsed Parse(string name)
    {
        var turntable = name.Contains("Turntable Track");
        var match = YardName.Match(name);
        if (!match.Success) return new Parsed(false, null, null, null, null, turntable);
        if (match.Groups[1].Success) return new Parsed(true, null, null, null, null, false);

        // "--", a track through a station, matches with an empty yard name.
        string? Group(int i) => match.Groups[i].Value is { Length: > 0 } value ? value : null;
        return new Parsed(true, Group(3), Group(4), Group(5), Group(7), false);
    }

    /// <summary>The track nearest to a place, or -1.</summary>
    private int TrackAt(Point3 at)
    {
        var best = -1;
        var nearest = SERVICE_POINT_REACH;
        for (var t = 0; t < _count; t++)
        foreach (var p in Layout.Tracks[t].Points)
        {
            var away = Math.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z));
            if (away < nearest) (best, nearest) = (t, away);
        }

        return best;
    }

    public int Count => _count;

    /// <summary>The tracks that have an end at this point.</summary>
    public IReadOnlyList<int> Touching(int node) => _touching[node];

    public int Nodes => _touching.Length;

    /// <summary>The points at the start and the end of a track.</summary>
    public (int A, int B) Ends(int track) => _ends[track];

    public double Length(int track) => _length[track];

    public bool IsNamedYard(int t) => _parsed[t] is { Yard: true, Station: not null, Name: not null };

    /// <summary>Whether a switch with this toe sorts into a yard.</summary>
    public bool IsYardSwitch(int node) => _switches.Any(sw => sw.Toe == node
        && sw.Tracks.Any(t => Tracks[t].Category is TrackCategory.Yard or TrackCategory.ExtraYard));

    public int End(int track, bool start) => start ? _ends[track].A : _ends[track].B;

    public int Other(int track, int node) => _ends[track].A != node ? _ends[track].A : _ends[track].B;

    private bool IsJunction(int t) => _switchOf[t] != null;

    private bool IsAbandonedName(int t) => _parsed[t] is { Yard: true, Station: not null, Name: "Abandoned" };

    private bool IsExtraYard(int t) => _parsed[t] is { Yard: true, Station: not null, Name: "A" };

    private bool IsParking(int t) =>
        _parsed[t] is { Yard: true, Station: not null } p
        && (p.Usage?.StartsWith("P") == true || p.Designation?.StartsWith("P") == true);

    private bool IsServiceName(int t)
    {
        var p = _parsed[t];
        return p.Turntable || (_serviceTracks.Contains(t) && !IsExtraYard(t)) || IsParking(t)
               || (p is { Yard: true, Station: not null } && (p.Usage == "D" || p.Name == "M" || p.Name?.StartsWith("T") == true));
    }

    private void Categorise()
    {
        var abandoned = Abandoned();
        var taken = new HashSet<int>(abandoned);

        var seeds = All(t => IsServiceName(t) && !taken.Contains(t));
        seeds.AddRange(TurntableConnections().Where(t => !taken.Contains(t) && !IsExtraYard(t) && !seeds.Contains(t)));
        var service = Grow(seeds, taken, false);
        taken.UnionWith(service);

        var yards = YardGroups(taken, out var yardEdges);
        taken.UnionWith(yards.Keys);

        var extra = Grow(All(t => IsExtraYard(t) && !taken.Contains(t)), taken, true);
        taken.UnionWith(extra);

        // Plain roads between the shunting limits of one station (balloon tracks) become station tracks, which moves the limits.
        var roads = new Dictionary<int, string>();
        Dictionary<int, string?> stations = [];
        HashSet<int> spurs = [];
        for (var round = 0; round < MAX_LIMIT_ROUNDS; round++)
        {
            stations = StationTracks(yards, taken, abandoned, yardEdges, roads);
            var claimed = new HashSet<int>(taken.Concat(stations.Keys));
            spurs = Spurs(All(t => IsDeadEnd(t) && !claimed.Contains(t)), claimed);

            var everyStationTrack = new HashSet<int>(taken.Where(t => !abandoned.Contains(t)).Concat(stations.Keys));
            var names = StationNames(yards, stations, everyStationTrack);
            if (!BalloonTracks) break;

            var added = false;
            foreach (var road in RoadsBetweenLimits(everyStationTrack, names, spurs))
            {
                if (stations.ContainsKey(road.Key) || roads.ContainsKey(road.Key)) continue;
                roads.Add(road.Key, road.Value);
                added = true;
            }

            if (!added) break;
        }

        foreach (var t in abandoned) Set(t, TrackCategory.Abandoned, _parsed[t].Station);
        foreach (var t in service) Set(t, TrackCategory.Service, _parsed[t].Station);
        foreach (var pair in yards)
        {
            Set(pair.Key, TrackCategory.Yard, pair.Value.Station);
            Tracks[pair.Key].Yard = pair.Value.Yard;
        }

        foreach (var t in extra) Set(t, TrackCategory.ExtraYard, _parsed[t].Station);
        foreach (var pair in stations) Set(pair.Key, TrackCategory.Station, pair.Value);
        foreach (var t in spurs) Set(t, TrackCategory.Spur, null);

        // Service and extra yard tracks without a station in their name take the one of a track they touch.
        var all = StationNames(yards, stations, [.. All(t => Tracks[t].InStation)]);
        foreach (var pair in all) Tracks[pair.Key].Station ??= pair.Value;
    }

    private void Set(int track, TrackCategory category, string? station)
    {
        Tracks[track].Category = category;
        Tracks[track].Station = station;
    }

    private List<int> All(Func<int, bool> predicate) => Enumerable.Range(0, _count).Where(predicate).ToList();

    private bool TouchesAny(int node, HashSet<int> set, int[] own) =>
        _touching[node].Any(o => Array.IndexOf(own, o) < 0 && set.Contains(o));

    private HashSet<int> Abandoned()
    {
        var abandoned = new HashSet<int>(All(IsAbandonedName));
        if (abandoned.Count == 0) return abandoned;

        bool CanTake(int t) => !abandoned.Contains(t) && !_parsed[t].Turntable && !IsNamedYard(t);

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var sw in _switches)
            {
                if (!sw.Tracks.All(CanTake)) continue;
                if (!TouchesAny(sw.Toe, abandoned, sw.Tracks) && !sw.Heels.All(h => TouchesAny(h, abandoned, sw.Tracks))) continue;
                abandoned.UnionWith(sw.Tracks);
                changed = true;
            }

            for (var t = 0; t < _count; t++)
            {
                var (a, b) = _ends[t];
                if (IsJunction(t) || a == b || !CanTake(t)) continue;
                if (TouchesAny(a, abandoned, [t]) && TouchesAny(b, abandoned, [t])) changed |= abandoned.Add(t);
            }
        }

        return abandoned;
    }

    /// <summary>Tracks with an end on the circle a turntable's bridge turns in.</summary>
    private IEnumerable<int> TurntableConnections()
    {
        foreach (var table in All(t => _parsed[t].Turntable))
        {
            var points = Layout.Tracks[table].Points;
            var (a, b) = (points[0], points[points.Length - 1]);
            var (x, z) = ((a.X + b.X) / 2, (a.Z + b.Z) / 2);
            var radius = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) / 2;

            for (var t = 0; t < _count; t++)
            {
                if (_parsed[t].Turntable) continue;
                var other = Layout.Tracks[t].Points;
                if (new[] { other[0], other[other.Length - 1] }.Any(p =>
                        Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) <= radius + 0.1))
                {
                    yield return t;
                }
            }
        }
    }

    /// <summary>Plain tracks from a node on, joined end to end, until a junction, a split or a track that may not be taken.</summary>
    private List<int> PlainRun(int track, int node, Func<int, bool> skip, Func<int, bool> canTake)
    {
        var run = new List<int>();
        var current = track;
        while (true)
        {
            var next = _touching[node].Where(o => o != current && !skip(o) && !run.Contains(o)).ToList();
            if (next.Count != 1 || IsJunction(next[0]) || !canTake(next[0])) return run;
            current = next[0];
            run.Add(current);
            node = Other(current, node);
        }
    }

    /// <summary>Service and extra yard tracks: their seeds, plain track to the next junction and the switches with both heels on them.</summary>
    private HashSet<int> Grow(List<int> seeds, HashSet<int> taken, bool shrink)
    {
        var grown = new HashSet<int>(seeds);
        bool CanTake(int t) => !grown.Contains(t) && !taken.Contains(t) && !_parsed[t].Turntable && !IsNamedYard(t);

        var changed = true;
        while (changed)
        {
            foreach (var t in grown.ToList())
            {
                foreach (var node in new[] { _ends[t].A, _ends[t].B })
                {
                    var run = PlainRun(t, node, grown.Contains, CanTake);
                    if (run.Sum(o => _length[o]) <= MAX_GROW_LENGTH) grown.UnionWith(run);
                }
            }

            changed = false;
            foreach (var sw in _switches)
            {
                if (!sw.Tracks.All(CanTake) || !sw.Heels.All(h => TouchesAny(h, grown, sw.Tracks))) continue;
                grown.UnionWith(sw.Tracks);
                changed = true;
            }
        }

        if (!shrink) return grown;

        // Loose ends are given up.
        var seedSet = new HashSet<int>(seeds);
        bool Removable(int t) => grown.Contains(t) && !IsJunction(t) && !seedSet.Contains(t);
        var unclaim = new HashSet<int>();
        foreach (var start in grown.Where(Removable))
        {
            foreach (var key in new[] { _ends[start].A, _ends[start].B })
            {
                if (TouchesAny(key, grown, [start])) continue;
                var (current, next) = (start, Other(start, key));
                unclaim.Add(current);
                while (true)
                {
                    var others = _touching[next].Where(o => o != current && grown.Contains(o)).ToList();
                    if (others.Count != 1 || !Removable(others[0]) || !unclaim.Add(others[0])) break;
                    current = others[0];
                    next = Other(current, next);
                }
            }
        }

        grown.ExceptWith(unclaim);
        return grown;
    }

    private Dictionary<int, (string Station, string Yard)> YardGroups(HashSet<int> excluded, out Dictionary<int, string> unclaimed)
    {
        var groups = new Dictionary<int, (string Station, string Yard)>();

        for (var t = 0; t < _count; t++)
        {
            var p = _parsed[t];
            if (IsNamedYard(t) && !excluded.Contains(t) && p.Name is not ("Abandoned" or "A" or "M") && !p.Name!.StartsWith("T")
                && !IsParking(t))
            {
                groups[t] = (p.Station!, p.Name);
            }
        }

        bool Unnamed(int t) => _parsed[t] is { Yard: true, Station: not null, Name: null };
        bool CanGrow(int t) => !IsJunction(t) && !_parsed[t].Turntable && !excluded.Contains(t) && !groups.ContainsKey(t)
                               && (_parsed[t].Station == null || _parsed[t].Name == null);

        var atEnd = new Dictionary<int, List<Points>>();
        foreach (var sw in _switches)
        {
            foreach (var end in sw.Ends)
            {
                if (!atEnd.TryGetValue(end, out var list)) atEnd[end] = list = [];
                list.Add(sw);
            }
        }

        List<(string, string)> GroupsAt(int node, int[] own) =>
            _touching[node].Where(o => Array.IndexOf(own, o) < 0 && groups.ContainsKey(o)).Select(o => groups[o]).ToList();

        // The first free switch met from a point over plain track, and the end of it that is reached.
        (Points Switch, int Node, double Travelled)? NextSwitch(int node, int[] own, HashSet<Points> seen, double travelled)
        {
            var crossed = new HashSet<int>(own);
            while (true)
            {
                if (atEnd.TryGetValue(node, out var here)
                    && here.FirstOrDefault(c => !seen.Contains(c) && !c.Tracks.Any(t => excluded.Contains(t) || groups.ContainsKey(t))) is { } found)
                {
                    return (found, node, travelled);
                }

                var others = _touching[node].Where(o => !crossed.Contains(o)).ToList();
                if (others.Count != 1 || IsJunction(others[0]) || !CanGrow(others[0])) return null;
                travelled += _length[others[0]];
                if (travelled > MAX_YARD_SWITCH_TRAVEL) return null;
                crossed.Add(others[0]);
                node = Other(others[0], node);
            }
        }

        bool YardNear(Points sw, int arrival, (string, string) group, int depth, HashSet<Points> seen, double travelled)
        {
            var reached = sw.Ends.Where(end => end != arrival && GroupsAt(end, sw.Tracks).Count == 0)
                            .Select(end => NextSwitch(end, sw.Tracks, seen, travelled))
                            .Where(r => r != null)
                            .Select(r => r!.Value)
                            .ToList();

            if (reached.Any(r => r.Node == r.Switch.Toe && r.Switch.Heels.Any(h => GroupsAt(h, r.Switch.Tracks).Contains(group)))) return true;

            return depth < MAX_YARD_SWITCH_DEPTH
                   && reached.Any(r => YardNear(r.Switch, r.Node, group, depth + 1, [.. seen, r.Switch], r.Travelled));
        }

        var added = true;
        while (added)
        {
            added = false;

            foreach (var t in groups.Keys.ToList())
            {
                var group = groups[t];
                foreach (var node in new[] { _ends[t].A, _ends[t].B })
                {
                    var run = PlainRun(t, node, groups.ContainsKey,
                        o => CanGrow(o) && (_parsed[o].Station == null || _parsed[o].Station == group.Station));
                    if (run.Sum(o => _length[o]) > MAX_GROW_LENGTH) continue;
                    foreach (var o in run) groups[o] = group;
                }
            }

            foreach (var sw in _switches)
            {
                if (sw.Tracks.Any(t => excluded.Contains(t) || groups.ContainsKey(t))) continue;

                var toe = GroupsAt(sw.Toe, sw.Tracks);
                var heels = sw.Heels.Select(h => GroupsAt(h, sw.Tracks)).ToList();
                (string Station, string Yard)? found = null;

                bool UnnamedOf(int node, string station) =>
                    _touching[node].Any(o => Array.IndexOf(sw.Tracks, o) < 0 && !excluded.Contains(o) && Unnamed(o) && _parsed[o].Station == station);

                foreach (var group in toe.Concat(heels.SelectMany(h => h)))
                {
                    var inToe = toe.Contains(group);
                    var on = heels.Count(h => h.Contains(group));
                    var other = sw.Heels.Where((_, i) => !heels[i].Contains(group)).Any(h => UnnamedOf(h, group.Item1));
                    if ((inToe && on > 0) || on == heels.Count || (on > 0 && other) || (inToe && other))
                    {
                        found = group;
                        break;
                    }
                }

                for (var i = 0; found == null && i < heels.Count; i++)
                {
                    foreach (var group in heels[i])
                    {
                        if (!YardNear(sw, sw.Heels[i], group, 1, [sw], 0.0)) continue;
                        found = group;
                        break;
                    }
                }

                if (found is not { } yard) continue;
                foreach (var t in sw.Tracks) groups[t] = yard;
                added = true;
            }

            var grew = true;
            while (grew)
            {
                grew = false;
                for (var t = 0; t < _count; t++)
                {
                    if (!Unnamed(t) || groups.ContainsKey(t) || excluded.Contains(t) || IsJunction(t)) continue;

                    foreach (var o in _touching[_ends[t].A].Concat(_touching[_ends[t].B]))
                    {
                        if (o == t || !groups.TryGetValue(o, out var group) || group.Station != _parsed[t].Station) continue;
                        groups[t] = group;
                        grew = added = true;
                        break;
                    }
                }
            }
        }

        // Loose ends are given up: from an end that touches no other yard track, up to the first switch or named track.
        var gone = new Dictionary<int, string>();
        bool Loose(int t) => groups.ContainsKey(t) && !IsJunction(t) && !IsNamedYard(t);
        foreach (var start in groups.Keys.Where(Loose))
        {
            foreach (var key in new[] { _ends[start].A, _ends[start].B })
            {
                if (_touching[key].Any(o => o != start && groups.ContainsKey(o))) continue;
                var (current, next) = (start, Other(start, key));
                gone[current] = groups[current].Station;
                while (true)
                {
                    var others = _touching[next].Where(o => o != current && groups.ContainsKey(o)).ToList();
                    if (others.Count != 1 || !Loose(others[0]) || gone.ContainsKey(others[0])) break;
                    current = others[0];
                    gone[current] = groups[current].Station;
                    next = Other(current, next);
                }
            }
        }

        foreach (var t in gone.Keys) groups.Remove(t);
        unclaimed = gone;
        return groups;
    }

    private Dictionary<int, string?> StationTracks(Dictionary<int, (string Station, string Yard)> yards, HashSet<int> taken,
                                                   HashSet<int> abandoned, Dictionary<int, string> yardEdges,
                                                   Dictionary<int, string> roads)
    {
        var stations = new Dictionary<int, string?>();

        bool CanAdd(int t) => !taken.Contains(t) && !stations.ContainsKey(t) && !_parsed[t].Turntable && !IsNamedYard(t);
        bool Counts(int t) => (taken.Contains(t) && !abandoned.Contains(t)) || stations.ContainsKey(t);
        string? NameOf(int t) => yards.TryGetValue(t, out var yard) ? yard.Station : stations.TryGetValue(t, out var s) ? s : null;
        IEnumerable<int> Touching(int t) => _touching[_ends[t].A].Concat(_touching[_ends[t].B]).Where(o => o != t);

        for (var t = 0; t < _count; t++)
        {
            if (_parsed[t].Yard && _parsed[t].Name != "Abandoned" && CanAdd(t)) stations[t] = _parsed[t].Station;
        }

        foreach (var pair in yardEdges.Concat(roads))
        {
            if (CanAdd(pair.Key)) stations[pair.Key] = pair.Value;
        }

        void NameStations()
        {
            var spread = true;
            while (spread)
            {
                spread = false;
                foreach (var t in stations.Where(p => p.Value == null).Select(p => p.Key).ToList())
                {
                    var name = Touching(t).Select(NameOf).FirstOrDefault(n => n != null);
                    if (name == null) continue;
                    stations[t] = name;
                    spread = true;
                }
            }
        }

        while (true)
        {
            var addedAny = false;
            var added = true;
            while (added)
            {
                added = false;
                foreach (var sw in _switches)
                {
                    if (!sw.Tracks.All(CanAdd)) continue;
                    var touched = sw.Ends.SelectMany(e => _touching[e]).Where(o => Array.IndexOf(sw.Tracks, o) < 0 && Counts(o)).ToList();
                    if (touched.Count == 0) continue;
                    var name = touched.Select(NameOf).FirstOrDefault(n => n != null);
                    foreach (var t in sw.Tracks) stations[t] = name;
                    added = addedAny = true;
                }
            }

            NameStations();

            // Gaps between two tracks of one station are filled.
            var filled = true;
            while (filled)
            {
                filled = false;
                for (var t = 0; t < _count; t++)
                {
                    if (!CanAdd(t) || _length[t] > MAX_STATION_JOIN_LENGTH) continue;
                    var (a, b) = _ends[t];
                    var at = new[] { a, b }.Select(n => _touching[n].Where(o => o != t && Counts(o)).Take(1).ToList()).ToList();
                    if (at.Any(x => x.Count == 0)) continue;
                    var (first, second) = (NameOf(at[0][0]), NameOf(at[1][0]));
                    if (first != null && second != null && first != second) continue;
                    stations[t] = first ?? second;
                    filled = true;
                }
            }

            NameStations();
            if (!addedAny) return stations;
        }
    }

    private bool IsDeadEnd(int t)
    {
        var (a, b) = _ends[t];
        return !IsJunction(t) && !_parsed[t].Turntable && a != b && (_touching[a].Count == 1) != (_touching[b].Count == 1);
    }

    private HashSet<int> Spurs(List<int> seeds, HashSet<int> claimed)
    {
        var spurs = new HashSet<int>(seeds);
        bool CanTake(int t) => !spurs.Contains(t) && !claimed.Contains(t) && !_parsed[t].Turntable;

        var added = true;
        while (added)
        {
            foreach (var t in spurs.ToList())
            {
                foreach (var node in new[] { _ends[t].A, _ends[t].B }) spurs.UnionWith(PlainRun(t, node, spurs.Contains, CanTake));
            }

            added = false;
            foreach (var sw in _switches)
            {
                if (!sw.Tracks.All(CanTake)) continue;
                if (!TouchesAny(sw.Toe, spurs, sw.Tracks) && !sw.Heels.All(h => TouchesAny(h, spurs, sw.Tracks))) continue;
                spurs.UnionWith(sw.Tracks);
                added = true;
            }

            for (var t = 0; t < _count; t++)
            {
                var (a, b) = _ends[t];
                if (IsJunction(t) || !CanTake(t) || a == b) continue;
                if (TouchesAny(a, spurs, [t]) && TouchesAny(b, spurs, [t])) spurs.Add(t);
            }
        }

        return spurs;
    }

    private Dictionary<int, string> StationNames(Dictionary<int, (string Station, string Yard)> yards,
                                                 Dictionary<int, string?> stations, HashSet<int> everyStationTrack)
    {
        var names = new Dictionary<int, string>();
        foreach (var t in everyStationTrack)
        {
            var name = yards.TryGetValue(t, out var yard) ? yard.Station
                : stations.TryGetValue(t, out var station) && station != null ? station
                : _parsed[t].Station;
            if (name != null) names[t] = name;
        }

        var spread = true;
        while (spread)
        {
            spread = false;
            foreach (var t in everyStationTrack)
            {
                if (names.ContainsKey(t)) continue;
                foreach (var o in _touching[_ends[t].A].Concat(_touching[_ends[t].B]))
                {
                    if (o == t || !names.TryGetValue(o, out var name)) continue;
                    names[t] = name;
                    spread = true;
                    break;
                }
            }
        }

        return names;
    }
}
