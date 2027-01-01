namespace tvardero.USSignals.Placement;

/// <summary>A distant signal to build, which announces the signal of the plan with the index <paramref name="Home" />.</summary>
/// <param name="Track">The track the signal stands next to.</param>
/// <param name="Point">Index into that track's points.</param>
/// <param name="AwayIsForward">Whether going farther from the announced signal means going towards the end of that track.</param>
/// <param name="Distance">How far before the announced signal it stands.</param>
internal sealed record PlannedDistant(int Home, int Track, int Point, bool AwayIsForward, double Distance);

/// <summary>
/// Decides where distant signals stand: on the open line, the rulebook's farthest distance before the signal
/// they announce, or closer if the signal before that one does not leave the room, down to its closest distance. There is none
/// where a train could take another way between the two.
/// </summary>
internal static class DistantPlanner
{
    private const double STEP = 2.0;

    private readonly record struct Spot(int Track, int Point, bool Forward, double Distance);

    public static List<PlannedDistant> Plan(SignalPlan plan)
    {
        var (layout, variables) = (plan.Map.Layout, plan.Map.Variables);
        double maxDistance = variables.MaxDistantDistance, minDistance = variables.MinDistantDistance;
        var signalled = new HashSet<(int, int)>(plan.Signals.Where(s => s.Switch >= 0).Select(s => (s.Switch, s.Port)));
        var distants = new List<PlannedDistant>();

        for (var home = 0; home < plan.Signals.Count; home++)
        {
            // Of two signals before one switch, only the first a train meets is announced.
            if (!plan.Signals[home].Advance && plan.Signals.Any(s => s.Advance && (s.Switch, s.Port) == (plan.Signals[home].Switch, plan.Signals[home].Port)))
                continue;
            var (line, length) = Behind(layout, plan.Map, signalled, plan.Signals[home], maxDistance + variables.DistantSwitchGap);
            var limit = Math.Min(maxDistance, length - variables.DistantSwitchGap);
            if (limit < minDistance) continue;

            // As far back as there is room for, then closer until the place is on the open line and clear of other tracks.
            for (var i = line.Count - 1; i >= 0; i--)
            {
                var spot = line[i];
                if (spot.Distance > limit) continue;
                if (spot.Distance < minDistance) break;
                if (!plan.Map.Tracks[spot.Track].OpenLine || !Clear(layout, spot, variables)) continue;

                distants.Add(new PlannedDistant(home, spot.Track, spot.Point, spot.Forward, spot.Distance));
                break;
            }
        }

        return distants;
    }

    /// <summary>
    /// The line a train comes over to reach the signal, from the signal backwards, as far as there is only one way: up to the
    /// signal before, a junction or the end of the track. Switches into spurs are passed, as a train cannot go on through them.
    /// </summary>
    /// <returns>Places along it about <see cref="STEP" /> apart, and its length.</returns>
    private static (List<Spot> Line, double Length) Behind(TrackLayout layout, StationMap map, HashSet<(int, int)> signalled,
                                                           PlannedSignal signal, double maxDistance)
    {
        var line = new List<Spot>();
        var visited = new HashSet<(int, bool)>();
        var (track, forward) = (signal.Track, signal.AwayIsForward);
        var i = signal.Point;
        var walked = 0.0;
        var previous = layout.Tracks[track].Points[i];

        // No need to know more than the farthest a distant can stand.
        while (walked <= maxDistance && visited.Add((track, forward)))
        {
            var points = layout.Tracks[track].Points;
            for (; i >= 0 && i < points.Length; i += forward ? 1 : -1)
            {
                walked += TrackLayout.Distance(previous, points[i]);
                previous = points[i];
                if (line.Count == 0 || walked - line[^1].Distance >= STEP) line.Add(new Spot(track, i, forward, walked));
            }

            var next = forward ? layout.Tracks[track].End : layout.Tracks[track].Start;
            if (next.Switch >= 0)
            {
                if (Through(layout, map, signalled, next) is not { } through) break;
                (track, forward) = through;
            }
            else if (next.Track >= 0) (track, forward) = (next.Track, next.TrackStart);
            else break;

            i = forward ? 0 : layout.Tracks[track].Points.Length - 1;
        }

        return (line, walked);
    }

    /// <summary>
    /// The track on the other side of a switch, if it is the only way a train can have come from and no signal stands before it
    /// there.
    /// </summary>
    private static (int Track, bool Start)? Through(TrackLayout layout, StationMap map, HashSet<(int, int)> signalled, Connection at)
    {
        var ports = layout.Switches[at.Switch].Ports;
        var otherLegs = Enumerable.Range(1, ports.Length - 1).Where(p => p != at.Port && !IsSpur(layout, map, ports[p])).ToArray();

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

        return signalled.Contains((at.Switch, from)) ? null : ports[from];
    }

    private static bool IsSpur(TrackLayout layout, StationMap map, (int Track, bool Start) from)
    {
        var (track, start) = from;
        var visited = new HashSet<int>();

        while (visited.Add(track))
        {
            if (map.IsSpur(track)) return true;
            var next = start ? layout.Tracks[track].End : layout.Tracks[track].Start;
            if (next.Switch >= 0 || next.Track < 0) break;
            (track, start) = (next.Track, next.TrackStart);
        }

        return false;
    }

    /// <summary>Whether the signal beside this place is clear of every other track.</summary>
    private static bool Clear(TrackLayout layout, Spot spot, SignalPlacementVariables variables)
    {
        var points = layout.Tracks[spot.Track].Points;
        var p = points[spot.Point];
        var before = points[Math.Max(spot.Point - 1, 0)];
        var after = points[Math.Min(spot.Point + 1, points.Length - 1)];
        var (x, z) = (after.X - before.X, after.Z - before.Z);
        if (!spot.Forward) (x, z) = (-x, -z);
        var size = Math.Sqrt(x * x + z * z);
        if (size < 1e-6) return false;

        // The signal faces the train, which comes from farther back, and stands on the train's right.
        var (sx, sz) = (p.X - z / size * variables.MastSide, p.Z + x / size * variables.MastSide);

        var clearance = (variables.TrainWidth + variables.MastWidth) / 2;
        for (var t = 0; t < layout.Tracks.Count; t++)
        {
            if (t == spot.Track) continue;

            foreach (var other in layout.Tracks[t].Points)
            {
                var (dx, dz) = (other.X - sx, other.Z - sz);
                if (dx * dx + dz * dz < clearance * clearance && Math.Abs(other.Y - p.Y) < 4.0) return false;
            }
        }

        return true;
    }
}
