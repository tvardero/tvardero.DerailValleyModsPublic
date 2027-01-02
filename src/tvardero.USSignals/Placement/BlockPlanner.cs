namespace tvardero.USSignals.Placement;

/// <summary>A distant signal to build, which announces the signal of the plan with the index <paramref name="Home" />.</summary>
/// <param name="Track">The track the signal stands next to.</param>
/// <param name="Point">Index into that track's points.</param>
/// <param name="AwayIsForward">Whether going farther from the announced signal means going towards the end of that track.</param>
/// <param name="Distance">How far before the announced signal it stands.</param>
internal sealed record PlannedDistant(int Home, int Track, int Point, bool AwayIsForward, double Distance);

/// <summary>A piece of one track that is part of a stretch of open line.</summary>
/// <param name="Forward">Whether the stretch's trains run towards the end of the track.</param>
/// <param name="Offset">
/// How far along the stretch a train is when it enters the whole track. Below zero if the stretch begins part way into it.
/// </param>
internal readonly record struct LineSegment(int Track, bool Forward, double Offset, double Length);

/// <summary>An intermediate signal.</summary>
/// <param name="At">How far along its stretch it stands.</param>
/// <param name="Number">Its number plate: the distance from the station in hundreds of metres.</param>
internal sealed record PlannedIntermediate(int Track, int Point, bool AwayIsForward, double At, string Number);

/// <summary>
/// A stretch of open line before a signal of the plan, for the trains running towards that signal, which is divided into
/// blocks by intermediate signals.
/// </summary>
/// <param name="Home">The signal of the plan at its end.</param>
/// <param name="Signals">In the order a train comes to them.</param>
/// <param name="Origin">The station the numbers count from and the direction of its trains, such as "HB E".</param>
internal sealed record PlannedLine(int Home, double Length, List<LineSegment> Segments, List<PlannedIntermediate> Signals,
                                   string Origin);

internal sealed record BlockPlan(List<PlannedDistant> Distants, List<PlannedLine> Lines);

/// <summary>
/// Divides the stretches of open line between two signals of one direction into blocks. The first and the last block are at
/// least a minimal block long, those between at least as long, or half as long with four state block signalling.
/// <list type="bullet">
/// <item>A stretch of one block has a distant as far before its signal as the rulebook's largest distance, or closer, down to
/// its smallest one, which it also keeps to every signal behind it.</item>
/// <item>A stretch of two blocks has a distant where they meet.</item>
/// <item>A longer one has an intermediate signal at every block boundary.</item>
/// </list>
/// A distant stands only on open line outside posts, and never past a switch from its signal. A stretch of two blocks whose
/// boundary does not allow that gets the distant of a stretch of one block.
/// A line with signals for both directions is split once: the boundaries are the same places for both, with the signals back to
/// back, and the blocks of both are at least as long as said.
/// Without intermediate signals in the rulebook, every stretch is treated as one block.
/// </summary>
internal sealed class BlockPlanner
{
    private const double STEP = 2.0;

    /// <summary>How far behind a signal others and stations are looked for.</summary>
    private const double BEHIND_REACH = 20000.0;

    /// <summary>A place on the line behind a signal, <paramref name="Distance" /> before it.</summary>
    /// <param name="Away">Whether going farther from the signal means going towards the end of the track.</param>
    private readonly record struct Spot(int Track, int Point, bool Away, double Distance);

    /// <param name="Switches">How far back from the signal the switches on the way are, spur switches included.</param>
    private sealed record Stretch(List<Spot> Spots, List<(int Track, bool Away, double Near, double From)> Tracks, double Length,
                                  List<double> Switches)
    {
        public double ToSwitch => Switches.Count > 0 ? Switches[0] : double.PositiveInfinity;
    }

    private readonly SignalPlan _plan;
    private readonly StationMap _map;
    private readonly TrackLayout _layout;
    private readonly SignalPlacementVariables _v;
    private readonly HashSet<(int, int)> _signalled;

    /// <summary>The signals of the plan on each track, by the way they face.</summary>
    private readonly ILookup<(int Track, bool Away), int> _standing;

    private BlockPlanner(SignalPlan plan)
    {
        (_plan, _map, _layout, _v) = (plan, plan.Map, plan.Map.Layout, plan.Map.Variables);
        _signalled = new HashSet<(int, int)>(plan.Signals.Where(s => s.Switch >= 0).Select(s => (s.Switch, s.Port)));
        _standing = plan.Signals.Select((s, i) => (s, i)).ToLookup(x => (x.s.Track, x.s.AwayIsForward), x => x.s.Point);
    }

    public static BlockPlan Plan(SignalPlan plan) => new BlockPlanner(plan).Run();

    private BlockPlan Run()
    {
        var blocks = new BlockPlan([], []);

        var stretches = new Dictionary<int, Stretch>();
        for (var home = 0; home < _plan.Signals.Count; home++)
        {
            var signal = _plan.Signals[home];
            // Of two signals before one switch, only the first a train meets is announced.
            if (!signal.Advance && _plan.Signals.Any(s => s.Advance && (s.Switch, s.Port) == (signal.Switch, signal.Port))) continue;

            stretches[home] = Behind(signal);
        }

        var partners = stretches.Keys.ToDictionary(home => home, home => Partner(stretches, home));

        foreach (var home in stretches.Keys)
        {
            var partner = partners[home] is var (other, turn) && partners[other] is var (back, _) && back == home
                ? partners[home]
                : null;

            // A shared line is split when the first of its two is come to.
            if (partner is var (first, _) && first < home) continue;

            Split(blocks, stretches, home, partner);
        }

        return blocks;
    }

    /// <summary>The stretch for the other direction over the same line as the one before a signal.</summary>
    /// <returns>
    /// Its signal, and the distance back from either signal to a place added to the one from the other. Null if no stretch shares
    /// more than half of the shorter of the two.
    /// </returns>
    private (int Home, double Turn)? Partner(Dictionary<int, Stretch> stretches, int home)
    {
        var stretch = stretches[home];
        (int Home, double Turn)? best = null;
        var most = 0.0;

        foreach (var other in stretches.Keys)
        foreach (var a in stretch.Tracks)
        foreach (var b in stretches[other].Tracks)
        {
            if (a.Track != b.Track || a.Away == b.Away) continue;

            // Back from one signal the track is entered at its start, back from the other at its end.
            var turn = a.From - a.Near + b.From - b.Near + _map.Length(a.Track);
            var shared = Math.Min(stretch.Length, turn) - Math.Max(0.0, turn - stretches[other].Length);
            if (shared > most && shared > Math.Min(stretch.Length, stretches[other].Length) / 2) (most, best) = (shared, (other, turn));
        }

        return best;
    }

    /// <summary>Divides the line before a signal into blocks, for both directions if it has a partner.</summary>
    private void Split(BlockPlan blocks, Dictionary<int, Stretch> stretches, int home, (int Home, double Turn)? partner)
    {
        var stretch = stretches[home];
        var length = stretch.Length;
        // Places along the stretch: what both directions share, and what the blocks are spread evenly over.
        var (start, end) = (0.0, length);
        var (from, to) = (0.0, length);

        if (partner is var (other, turn))
        {
            var otherHome = length - turn;
            var otherFar = otherHome + stretches[other].Length;
            (start, end) = (Math.Max(0.0, otherHome), Math.Min(length, otherFar));
            (from, to) = (otherHome / 2, (length + otherFar) / 2);
        }

        var count = _v.Intermediates ? Blocks(end - start) : 1;
        List<Spot>? boundaries = null;
        while (count > 1 && (boundaries = Boundaries(stretch, count, start, end, from, to, partner != null)) == null) count--;

        Add(home, boundaries);
        // The same places seen by the other direction, in the order its trains come to them.
        if (partner is var (second, sum))
            Add(second, boundaries?.AsEnumerable().Reverse()
                                  .Select(s => s with { Away = !s.Away, Distance = sum - s.Distance })
                                  .ToList());

        void Add(int signal, List<Spot>? places)
        {
            if (count > 2) Line(blocks, signal, stretches[signal], places!);
            else if (count == 2 && places![0].Distance <= stretches[signal].ToSwitch)
                blocks.Distants.Add(new PlannedDistant(signal, places![0].Track, places[0].Point, places[0].Away, places[0].Distance));
            else Distant(blocks, signal);
        }
    }

    /// <summary>The shortest block between two intermediate signals.</summary>
    private double InnerBlock => _v.AbsStates == 4 ? _v.MinBlockLength / 2 : _v.MinBlockLength;

    /// <summary>The most blocks a stretch of this length holds.</summary>
    private int Blocks(double length)
    {
        var ends = 2 * _v.MinBlockLength;
        return length < ends ? 1 : 2 + (int)Math.Floor((length - ends) / InnerBlock);
    }

    /// <summary>
    /// The places between <paramref name="count" /> blocks, evenly if the end blocks are then long enough, in the order a train
    /// comes to them. Null if they do not fit.
    /// </summary>
    private List<Spot>? Boundaries(Stretch stretch, int count, double start, double end, double from, double to, bool bothSides)
    {
        var endBlock = Math.Max(_v.MinBlockLength, (to - from) / count);
        var inner = count > 2 ? (to - from - 2 * endBlock) / (count - 2) : 0.0;
        var placed = new List<Spot>();
        var previous = start;

        for (var k = 1; k < count; k++)
        {
            // Places are measured from the home signal, boundaries along the stretch.
            var earliest = previous + (k == 1 ? _v.MinBlockLength : InnerBlock);
            var latest = end - _v.MinBlockLength - (count - 1 - k) * InnerBlock;
            var at = from + endBlock + (k - 1) * inner;
            // Of two blocks, the place between is a distant's.
            if (Boundary(stretch, at, earliest, latest, bothSides, count == 2) is not { } spot) return null;
            placed.Add(spot);
            previous = stretch.Length - spot.Distance;
        }

        return placed;
    }

    /// <summary>A stretch with a signal at every boundary.</summary>
    private void Line(BlockPlan blocks, int home, Stretch stretch, List<Spot> placed)
    {
        var length = stretch.Length;
        var heading = Heading(stretch, home);
        var station = StationBehind(_plan.Signals[home]);
        var signals = placed.Select(spot => new PlannedIntermediate(spot.Track, spot.Point, spot.Away, length - spot.Distance,
                                Number(station is var (_, distance) ? distance - spot.Distance : length - spot.Distance)))
                            .ToList();
        var segments = stretch.Tracks.Select(t =>
        {
            var size = _map.Length(t.Track);
            // The distance along the stretch at which a train enters the whole track, part of which may be past the home signal.
            return new LineSegment(t.Track, !t.Away, length - t.From + t.Near - size, size);
        }).ToList();

        blocks.Lines.Add(new PlannedLine(home, length, segments, signals, $"{station?.Name ?? "ML"} {heading}"));
        return;

        static string Number(double metres) =>
            ((int)Math.Round(Math.Max(metres, 0) / 100.0, MidpointRounding.AwayFromZero)).ToString();
    }

    /// <summary>The place nearest to a boundary, between the two given, where a signal is clear of other tracks.</summary>
    private Spot? Boundary(Stretch stretch, double at, double earliest, double latest, bool bothSides, bool distant)
    {
        foreach (var spot in stretch.Spots.Where(s => stretch.Length - s.Distance >= earliest && stretch.Length - s.Distance <= latest)
                                    .OrderBy(s => Math.Abs(stretch.Length - s.Distance - at)))
        {
            // With signals for both directions, one stands on each side of the track.
            if (distant && !TakesDistant(spot.Track)) continue;
            // For the other direction the switch ahead is on the other side of the signal.
            if (!ClearOfSwitches(stretch, spot, bothSides)) continue;
            if (Clear(spot) && (!bothSides || Clear(spot with { Away = !spot.Away }))) return spot;
        }

        return null;
    }

    /// <summary>
    /// The open line a train comes over to reach the signal, from the signal backwards, as far as there is only one way: up to
    /// the signal before, a junction, a station or the end of the track. Switches into spurs are passed, as a train cannot go on
    /// through them.
    /// </summary>
    private Stretch Behind(PlannedSignal signal)
    {
        var spots = new List<Spot>();
        var tracks = new List<(int, bool, double, double)>();
        var visited = new HashSet<(int, bool)>();
        var (track, away) = (signal.Track, signal.AwayIsForward);
        var i = signal.Point;
        var walked = 0.0;
        var switches = new List<double>();

        while (_map.Tracks[track].OpenLine && visited.Add((track, away)))
        {
            var points = _layout.Tracks[track].Points;
            var from = walked;
            // How much of the track is nearer to the switch or end ahead than where the walk starts.
            var near = tracks.Count > 0 ? 0.0 : Along(track, away ? signal.Point : points.Length - 1 - signal.Point, away);
            var previous = points[i];
            var blocked = false;

            for (; i >= 0 && i < points.Length; i += away ? 1 : -1)
            {
                walked += TrackLayout.Distance(previous, points[i]);
                previous = points[i];
                // Another signal for these trains ends the stretch.
                if (walked > STEP && _standing[(track, away)].Contains(i))
                {
                    blocked = true;
                    break;
                }

                if (spots.Count == 0 || walked - spots[^1].Distance >= STEP) spots.Add(new Spot(track, i, away, walked));
            }

            tracks.Add((track, away, near, from));
            if (blocked) break;

            var next = away ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
            if (next.Switch >= 0)
            {
                switches.Add(walked);
                if (Through(next) is not { } through) break;
                (track, away) = through;
            }
            else if (next.Track >= 0) (track, away) = (next.Track, next.TrackStart);
            else break;

            i = away ? 0 : _layout.Tracks[track].Points.Length - 1;
        }

        return new Stretch(spots, tracks, walked, switches);
    }

    /// <summary>The length of a track from the end a walk enters it at to a point, counted in points from that end.</summary>
    private double Along(int track, int steps, bool away)
    {
        var points = _layout.Tracks[track].Points;
        var length = 0.0;
        for (var n = 1; n <= steps; n++)
        {
            var i = away ? n : points.Length - 1 - n;
            length += TrackLayout.Distance(points[away ? i - 1 : i + 1], points[i]);
        }

        return length;
    }

    /// <summary>Whether a signal at this place keeps the minimal junction clearance to the switches of the stretch.</summary>
    private bool ClearOfSwitches(Stretch stretch, Spot spot, bool bothSides) =>
        !stretch.Switches.Any(s => Math.Abs(spot.Distance - s) < _v.MinJunctionClearance && (bothSides || spot.Distance >= s));

    /// <summary>Whether a distant may stand beside this track: one of the open line, not of a post.</summary>
    private bool TakesDistant(int track) => _map.Tracks[track].Category == TrackCategory.Mainline;

    /// <summary>A distant for a stretch of one block.</summary>
    private void Distant(BlockPlan blocks, int home)
    {
        var signal = _plan.Signals[home];
        var stretch = Behind(signal);
        // It keeps the smallest distance to the signals behind it, on whichever way they are.
        var behind = SignalBehind(signal);
        var limit = Math.Min(Math.Min(_v.MaxDistantDistance, behind - _v.MinDistantDistance), stretch.ToSwitch);

        for (var i = stretch.Spots.Count - 1; i >= 0; i--)
        {
            var spot = stretch.Spots[i];
            if (spot.Distance > limit) continue;
            if (spot.Distance < _v.MinDistantDistance) break;
            if (!TakesDistant(spot.Track) || !ClearOfSwitches(stretch, spot, false) || !Clear(spot)) continue;

            blocks.Distants.Add(new PlannedDistant(home, spot.Track, spot.Point, spot.Away, spot.Distance));
            break;
        }
    }

    /// <summary>
    /// Follows every way back from a signal, nearest first, until <paramref name="found" /> answers for a track: it is given the
    /// track, the way the walk runs, the point it enters at and the distance there.
    /// </summary>
    private T? Back<T>(PlannedSignal signal, Func<int, bool, int, double, T?> found) where T : class
    {
        var open = new SortedSet<(double Distance, int Track, bool Away, int Point)>
        {
            (0.0, signal.Track, signal.AwayIsForward, signal.Point),
        };
        var visited = new HashSet<(int, bool)>();

        while (open.Count > 0)
        {
            var at = open.Min;
            open.Remove(at);
            if (at.Distance > BEHIND_REACH) break;
            if (at.Distance > 0.0 && !visited.Add((at.Track, at.Away))) continue;
            if (found(at.Track, at.Away, at.Point, at.Distance) is { } result) return result;

            var points = _layout.Tracks[at.Track].Points;
            var end = at.Away ? points.Length - 1 : 0;
            var distance = at.Distance + Length(at.Track, at.Point, end);

            var next = at.Away ? _layout.Tracks[at.Track].End : _layout.Tracks[at.Track].Start;
            if (next.Switch >= 0)
            {
                var ports = _layout.Switches[next.Switch].Ports;
                for (var port = 0; port < ports.Length; port++)
                    if ((next.Port == 0) != (port == 0)) Add(ports[port].Track, ports[port].Start);
            }
            else if (next.Track >= 0) Add(next.Track, next.TrackStart);

            void Add(int track, bool start) =>
                open.Add((distance, track, start, start ? 0 : _layout.Tracks[track].Points.Length - 1));
        }

        return null;
    }

    private double Length(int track, int from, int to)
    {
        var points = _layout.Tracks[track].Points;
        var length = 0.0;
        for (var i = Math.Min(from, to) + 1; i <= Math.Max(from, to); i++) length += TrackLayout.Distance(points[i - 1], points[i]);
        return length;
    }

    /// <summary>How far back the nearest signal for the same direction is.</summary>
    private double SignalBehind(PlannedSignal signal)
    {
        var found = Back<object>(signal, (track, away, point, distance) =>
        {
            var behind = _standing[(track, away)].Where(p => away ? p >= point : p <= point)
                                                 .Where(p => distance > 0.0 || p != point)
                                                 .Select(p => distance + Length(track, point, p))
                                                 .ToList();
            return behind.Count > 0 ? behind.Min() : null;
        });
        return found is double d ? d : double.PositiveInfinity;
    }

    /// <summary>The nearest station behind a signal, and how far back it begins.</summary>
    private (string Name, double Distance)? StationBehind(PlannedSignal signal)
    {
        var found = Back<Tuple<string, double>>(signal, (track, _, _, distance) =>
            _map.Tracks[track] is { InStation: true, Station: { } name } ? Tuple.Create(name, distance) : null);
        return found is var (station, at) ? (station, at) : null;
    }

    /// <summary>The compass direction from the beginning of a stretch to its signal.</summary>
    private string Heading(Stretch stretch, int home)
    {
        var signal = _plan.Signals[home];
        var to = _layout.Tracks[signal.Track].Points[signal.Point];
        var far = stretch.Spots[^1];
        var from = _layout.Tracks[far.Track].Points[far.Point];
        var degrees = (Math.Atan2(to.X - from.X, to.Z - from.Z) * 180.0 / Math.PI + 360.0) % 360.0;
        return new[] { "N", "E", "S", "W" }[(int)Math.Round(degrees / 90.0) % 4];
    }

    /// <summary>
    /// The track on the other side of a switch, if it is the only way a train can have come from and no signal stands before it
    /// there.
    /// </summary>
    private (int Track, bool Start)? Through(Connection at)
    {
        var ports = _layout.Switches[at.Switch].Ports;
        var otherLegs = Enumerable.Range(1, ports.Length - 1).Where(p => p != at.Port && !IsSpur(ports[p])).ToArray();

        // Out of the stem, a train may have come from either leg. Out of a leg, it might as well have taken another one.
        int from;
        if (at.Port == 0)
        {
            if (otherLegs.Length != 1) return null;
            from = otherLegs[0];
        }
        else
        {
            if (otherLegs.Length != 0) return null;
            from = 0;
        }

        return _signalled.Contains((at.Switch, from)) ? null : ports[from];
    }

    private bool IsSpur((int Track, bool Start) from)
    {
        var (track, start) = from;
        var visited = new HashSet<int>();

        while (visited.Add(track))
        {
            if (_map.IsSpur(track)) return true;
            var next = start ? _layout.Tracks[track].End : _layout.Tracks[track].Start;
            if (next.Switch >= 0 || next.Track < 0) break;
            (track, start) = (next.Track, next.TrackStart);
        }

        return false;
    }

    /// <summary>Whether a signal beside this place is clear of every other track.</summary>
    private bool Clear(Spot spot)
    {
        var points = _layout.Tracks[spot.Track].Points;
        var p = points[spot.Point];
        var before = points[Math.Max(spot.Point - 1, 0)];
        var after = points[Math.Min(spot.Point + 1, points.Length - 1)];
        var (x, z) = (after.X - before.X, after.Z - before.Z);
        if (!spot.Away) (x, z) = (-x, -z);
        var size = Math.Sqrt(x * x + z * z);
        if (size < 1e-6) return false;

        // The signal faces the train, which comes from farther back, and stands on the train's right.
        var (sx, sz) = (p.X - z / size * _v.MastSide, p.Z + x / size * _v.MastSide);

        var clearance = (_v.TrainWidth + _v.MastWidth) / 2;
        for (var t = 0; t < _layout.Tracks.Count; t++)
        {
            if (t == spot.Track) continue;

            foreach (var other in _layout.Tracks[t].Points)
            {
                var (dx, dz) = (other.X - sx, other.Z - sz);
                if (dx * dx + dz * dz < clearance * clearance && Math.Abs(other.Y - p.Y) < 4.0) return false;
            }
        }

        return true;
    }
}
