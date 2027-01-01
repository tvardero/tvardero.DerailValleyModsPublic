namespace tvardero.USSignals.Placement;

// The mainline, as findMainline of js/sim/stationmap.js on the community map fork works it out.
internal sealed partial class StationMap
{
    /// <summary>Where a switch is: trains pass one only between its single track and one of its legs.</summary>
    private readonly HashSet<int> _switchNodes = [];

    private readonly HashSet<(int Node, int Track)> _toeTracks = [];

    /// <summary>Whether a train can run from one track on to another at this point without reversing.</summary>
    public bool CanPass(int node, int from, int to) =>
        from != to && (!_switchNodes.Contains(node) || _toeTracks.Contains((node, from)) != _toeTracks.Contains((node, to)));

    /// <summary>Whether a train on this track can run from this point out of a station, to the open line.</summary>
    private bool Leaves(int node, int from) => _touching[node].Any(line => Tracks[line].OpenLine && CanPass(node, from, line));

    public bool IsPassthrough(int t) => Layout.Tracks[t].Name is var name && name.StartsWith("[Y]") && name.Contains("[--]")
                                        && _length[t] >= Variables.PassthroughLength;

    /// <summary>
    /// The mainline is the tracks sorted as mainline, the posts, and the passenger and passthrough tracks. A track of these
    /// in a station, with no way over the mainline to a station entry from either side, then gets from each side the shortest
    /// way to every station exit. Then a "--" track with an end that no station exit can be reached from leaves the mainline,
    /// with what it added to it. Last comes every way through a station from one of its entries to another, or back to the
    /// same one.
    /// </summary>
    private void FindMainline()
    {
        foreach (var sw in Layout.Switches)
        {
            var node = End(sw.Ports[0].Track, sw.Ports[0].Start);
            _toeTracks.Add((node, sw.Ports[0].Track));
            _switchNodes.Add(node);
        }

        for (var t = 0; t < _count; t++) Tracks[t].Mainline = Tracks[t].OpenLine || IsPlatform(t) || IsPassthrough(t);
        AddWaysToExits();
        foreach (var t in TracksBetweenEntries()) Tracks[t].Mainline = true;
    }

    /// <summary>
    /// The shortest ways from a track, leaving it by this node, to each station exit it can reach over the station tracks
    /// that may be run over. Gives for every exit the tracks of the way after the first one.
    /// </summary>
    private List<List<int>> ShortestExits(int first, int node, Func<int, bool> usable)
    {
        var ways = new Dictionary<int, List<int>>();
        var open = new SortedSet<(double Length, int Track, int Node)> { (0.0, first, node) };
        var previous = new Dictionary<(int Track, int Node), (int Track, int Node)?> { [(first, node)] = null };
        var best = new Dictionary<(int Track, int Node), double> { [(first, node)] = 0.0 };

        while (open.Count > 0)
        {
            var (length, track, at) = open.Min;
            open.Remove(open.Min);
            if (length > best[(track, at)]) continue;

            if (!ways.ContainsKey(at) && Leaves(at, track))
            {
                var way = new List<int>();
                for (var k = (Track: track, Node: at); previous[k] is { } back; k = back) way.Add(k.Track);
                ways[at] = way;
            }

            foreach (var next in _touching[at])
            {
                if (!usable(next) || !CanPass(at, track, next)) continue;
                var to = Other(next, at);
                var total = length + _length[next];
                if (best.TryGetValue((next, to), out var known) && known <= total) continue;
                best[(next, to)] = total;
                previous[(next, to)] = (track, at);
                open.Add((total, next, to));
            }
        }

        return ways.Values.ToList();
    }

    /// <summary>
    /// Adds the shortest ways out of the mainline tracks of a station that no mainline joins to an entry yet, except for the
    /// "--" tracks that are dead ended: those leave the mainline, with the ways they asked for.
    /// </summary>
    private void AddWaysToExits()
    {
        bool InStation(int t) => Tracks[t].InStation;
        bool Marked(int t) => Tracks[t].InStation && Tracks[t].Mainline;

        var before = Tracks.Select(t => t.Mainline).ToArray();
        var ways = new List<(int From, HashSet<int> Added)>();
        for (var t = 0; t < _count; t++)
        {
            if (!Marked(t)) continue;
            if (ShortestExits(t, _ends[t].A, Marked).Count > 0 || ShortestExits(t, _ends[t].B, Marked).Count > 0) continue;

            // These ways may run over any station track, named yard tracks too.
            var added = new HashSet<int>();
            foreach (var node in new[] { _ends[t].A, _ends[t].B })
            foreach (var way in ShortestExits(t, node, InStation))
                added.UnionWith(way);
            ways.Add((t, added));
        }

        foreach (var (_, added) in ways)
        foreach (var t in added)
            Tracks[t].Mainline = true;

        var dead = new HashSet<int>(All(t => Marked(t) && Layout.Tracks[t].Name.Contains("[--]")
                                             && (ShortestExits(t, _ends[t].A, InStation).Count == 0
                                                 || ShortestExits(t, _ends[t].B, InStation).Count == 0)));

        for (var t = 0; t < _count; t++) Tracks[t].Mainline = before[t];
        foreach (var (from, added) in ways)
        {
            if (dead.Contains(from)) continue;
            foreach (var t in added) Tracks[t].Mainline = true;
        }

        foreach (var t in dead) Tracks[t].Mainline = false;
    }

    /// <summary>
    /// The tracks of all ways from a station entry, where the station ends and the mainline outside it starts, to a station
    /// entry, without reversing. Of the named yard tracks, only those already on the mainline and the loading tracks of
    /// A yards are run over. A way may not use a track twice.
    /// </summary>
    private HashSet<int> TracksBetweenEntries()
    {
        bool Open(int t) => Tracks[t].InStation
                            && (!IsNamedYard(t) || Tracks[t].Mainline || (IsExtraYard(t) && _parsed[t].Usage == "L"));

        var found = new HashSet<int>();
        var way = new HashSet<int>();

        // Follows every way on from this track, which is left by this node.
        void Follow(int track, int node)
        {
            way.Add(track);
            if (Leaves(node, track)) found.UnionWith(way);
            foreach (var next in _touching[node])
            {
                if (!way.Contains(next) && Open(next) && CanPass(node, track, next)) Follow(next, Other(next, node));
            }

            way.Remove(track);
        }

        for (var first = 0; first < _count; first++)
        {
            if (!Open(first)) continue;
            foreach (var node in new[] { _ends[first].A, _ends[first].B })
            {
                if (Leaves(node, first)) Follow(first, Other(first, node));
            }
        }

        return found;
    }
}
