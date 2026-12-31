using System.Text.RegularExpressions;

namespace tvardero.USSignals.Placement;

/// <summary>What a station track is to the signals.</summary>
internal enum TrackKind
{
    /// <summary>None of the kinds below: open line, spurs, abandoned track and roads that belong to no yard.</summary>
    None,

    /// <summary>A way the mainline runs through a station, outside its yards.</summary>
    Mainline,

    /// <summary>The tracks and ladder of a yard that the mainline runs through.</summary>
    MainlineYard,

    /// <summary>Every other yard and the service areas, with their ladders.</summary>
    Other,
}

internal sealed partial class StationMap
{
    /// <summary>A yard's ladder is no farther than this from the end of its passthrough track.</summary>
    private const double LADDER_REACH = 600.0;

    /// <summary>A numbered yard track, for example "[Y]_[HB]_[B-04-O]".</summary>
    public static readonly Regex NumberedTrack = new(@"^\[Y\]_\[(?<yard>\w+\]_\[\w+)-\d+-(?<use>\w+)\]");

    /// <summary>The yards the mainline runs through, such as "HB]_[B".</summary>
    public readonly HashSet<string> MainlineYards = [];

    private bool IsPassthrough(int t) => _layout.Tracks[t].Name is var name && name.StartsWith("[Y]") && name.Contains("[--]")
                                         && _length[t] >= THROUGH_LENGTH;

    private string? YardOf(int t) =>
        NumberedTrack.Match(_layout.Tracks[t].Name) is { Success: true } m ? m.Groups["yard"].Value : null;

    /// <summary>
    /// The tracks a train can run on to after this one, each with whether it enters it at its start. With
    /// <paramref name="reversing" />, every track that joins there, as measured along the rails.
    /// </summary>
    private IEnumerable<(int Track, bool FromStart)> Onward(int track, bool fromStart, bool reversing = false)
    {
        var next = fromStart ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
        if (next.Switch < 0)
        {
            if (next.Track >= 0) yield return (next.Track, next.TrackStart);
            yield break;
        }

        var ports = _layout.Switches[next.Switch].Ports;
        for (var p = 0; p < ports.Length; p++)
        {
            // Trains pass a switch between the single track and one leg.
            if (reversing ? p != next.Port : (next.Port == 0) != (p == 0)) yield return (ports[p].Track, ports[p].Start);
        }
    }

    /// <summary>
    /// A yard has the mainline running through it if it has a passenger platform, or has a passthrough track or a track on the
    /// mainline and does not head into a dead end. A yards need the platform.
    /// </summary>
    private void FindKinds(HashSet<int> given)
    {
        var numbered = All(t => YardOf(t) != null);
        var through = new HashSet<string>(All(IsPassthrough).SelectMany(YardsJoinedBy));
        through.UnionWith(numbered.Where(t => Tracks[t].Mainline).Select(t => YardOf(t)!));

        foreach (var t in numbered)
        {
            var yard = YardOf(t)!;
            var platform = _parsed[t].Usage == "LP" || given.Contains(t);
            if (platform || (through.Contains(yard) && !yard.EndsWith("_[A") && ReachesMainline(t, true) && ReachesMainline(t, false)))
            {
                MainlineYards.Add(yard);
            }
        }

        foreach (var t in numbered) Tracks[t].Kind = MainlineYards.Contains(YardOf(t)!) ? TrackKind.MainlineYard : TrackKind.Other;
        foreach (var t in All(t => Tracks[t].Kind == TrackKind.None && Tracks[t].InStation && Tracks[t].Mainline))
        {
            Tracks[t].Kind = TrackKind.Mainline;
        }

        foreach (var t in All(IsPassthrough))
        {
            var yards = YardsJoinedBy(t).ToList();
            if (yards.Count > 0) Tracks[t].Kind = yards.Any(MainlineYards.Contains) ? TrackKind.MainlineYard : TrackKind.Other;
        }

        // A ladder that both kinds of yard use belongs to the yard with the mainline.
        Ladders(numbered.Where(t => Tracks[t].Kind == TrackKind.MainlineYard), TrackKind.MainlineYard);
        Ladders(All(t => Tracks[t].Kind == TrackKind.Other || (Tracks[t].Category == TrackCategory.Service && !Tracks[t].Mainline)),
            TrackKind.Other);
    }

    /// <summary>Gives the kind to all that trains run over between these tracks and the mainline or another yard track.</summary>
    private void Ladders(IEnumerable<int> from, TrackKind kind)
    {
        var open = new Stack<(int Track, bool FromStart)>();
        foreach (var t in from)
        {
            if (Tracks[t].Kind == TrackKind.None) Tracks[t].Kind = kind;
            open.Push((t, true));
            open.Push((t, false));
        }

        var visited = new HashSet<(int, bool)>();
        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            foreach (var next in Onward(at.Track, at.FromStart))
            {
                var info = Tracks[next.Track];
                // A yard with the mainline has no use for a way that leads only into other yard tracks.
                if (!info.InStation || info.Mainline || YardOf(next.Track) != null || (info.Kind != TrackKind.None && info.Kind != kind)
                    || (kind == TrackKind.MainlineYard && !ReachesMainline(next.Track, next.FromStart, true)))
                {
                    continue;
                }

                info.Kind = kind;
                open.Push(next);
            }
        }
    }

    /// <summary>Whether a train leaving this track this way can go on to the mainline without reversing.</summary>
    private bool ReachesMainline(int track, bool fromStart, bool ladderOnly = false)
    {
        var open = new Stack<(int Track, bool FromStart)>([(track, fromStart)]);
        var visited = new HashSet<(int, bool)>();

        while (open.Count > 0)
        {
            var at = open.Pop();
            if (!visited.Add(at)) continue;

            foreach (var next in Onward(at.Track, at.FromStart))
            {
                if (Tracks[next.Track].Mainline) return true;
                if (ladderOnly && YardOf(next.Track) != null) continue;
                open.Push(next);
            }
        }

        return false;
    }

    /// <summary>
    /// The yard whose ladder both ends of a passthrough track join: the one with the least track from those ends to its numbered
    /// tracks. A yard that only runs alongside is much farther by rail.
    /// </summary>
    private IEnumerable<string> YardsJoinedBy(int track)
    {
        var ends = new[] { YardsFrom(track, true), YardsFrom(track, false) };
        var totals = ends.SelectMany(end => end.Keys)
                         .Distinct()
                         .Select(yard => (Yard: yard, Ends: ends.Count(end => end.ContainsKey(yard)),
                             Length: ends.Sum(end => end.TryGetValue(yard, out var length) ? length : 0.0)))
                         .ToList();
        if (totals.Count == 0) return [];

        // A yard reached from more ends comes first.
        var best = totals.OrderByDescending(t => t.Ends).ThenBy(t => t.Length).First();
        return totals.Where(t => t.Ends == best.Ends && t.Length - best.Length < 1.0).Select(t => t.Yard);
    }

    /// <summary>How far each yard's nearest numbered track is by rail beyond one end of a passthrough track.</summary>
    private Dictionary<string, double> YardsFrom(int track, bool fromStart)
    {
        var found = new Dictionary<string, double>();
        var best = new Dictionary<(int Track, bool FromStart), double>();
        var open = new SortedSet<(double Length, int Track, bool FromStart)> { (0.0, track, fromStart) };

        while (open.Count > 0)
        {
            var (length, at, start) = open.Min;
            open.Remove(open.Min);

            foreach (var next in Onward(at, start, true))
            {
                if (next.Track == track) continue;

                if (YardOf(next.Track) is { } yard)
                {
                    if (!found.TryGetValue(yard, out var known) || length < known) found[yard] = length;
                    continue;
                }

                var total = length + _length[next.Track];
                if (IsPassthrough(next.Track) || total > LADDER_REACH || (best.TryGetValue(next, out var other) && other <= total)) continue;

                best[next] = total;
                open.Add((total, next.Track, next.FromStart));
            }
        }

        return found;
    }
}
