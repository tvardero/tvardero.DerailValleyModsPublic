namespace tvardero.USSignals.Placement;

/// <summary>Which kinds of route a signal can ever have in front of it.</summary>
[Flags]
internal enum RouteReach
{
    None = 0,

    /// <summary>A route with no diverging leg.</summary>
    Straight = 1,

    /// <summary>Such a route that ends at another signal rather than at the end of the track.</summary>
    StraightToSignal = 2,

    /// <summary>A route over the diverging leg of a switch.</summary>
    Diverging = 4,

    /// <summary>Such a route that ends at another signal rather than at the end of the track.</summary>
    DivergingToSignal = 8,

    /// <summary>Not a route: the signal can show restricting.</summary>
    Restricting = 16,

    /// <summary>A route with no diverging leg that ends at a signal which has a diverging route.</summary>
    StraightToDiverging = 32,

    /// <summary>A route over a diverging leg that ends at such a signal.</summary>
    DivergingToDiverging = 64,

    /// <summary>A distant signal. It has no routes of its own, only what the signal it announces can show.</summary>
    Distant = 128,

    /// <summary>A distant whose signal can let a train go straight.</summary>
    DistantClear = 256,

    /// <summary>A distant whose signal can have a diverging route.</summary>
    DistantDiverging = 512,

    /// <summary>A distant whose signal can show restricting.</summary>
    DistantRestricting = 1024,

    /// <summary>An intermediate block signal.</summary>
    Intermediate = 2048,

    /// <summary>An intermediate signal of four state block signalling.</summary>
    FourState = 4096,

    /// <summary>An intermediate signal, the last before a signal that has a diverging route.</summary>
    HomeDiverging = 8192,

    /// <summary>A straight route to a signal that can show approach diverging.</summary>
    AheadDiverging = 16384,

    /// <summary>A straight route to a signal that can show restricting.</summary>
    StraightToRestricting = 32768,

    /// <summary>A route over a diverging leg to such a signal.</summary>
    DivergingToRestricting = 65536,

    /// <summary>A straight route to a signal that can show approach restricting.</summary>
    AheadRestricting = 131072,

    AnyStraight = Straight | StraightToSignal,
    All = AnyStraight | Diverging | DivergingToSignal | Restricting | StraightToDiverging | DivergingToDiverging
          | AheadDiverging | StraightToRestricting | DivergingToRestricting | AheadRestricting,
    AnyDistant = Distant | DistantClear | DistantDiverging | DistantRestricting,
}

/// <summary>
/// Follows every route from a signal, whatever way the switches are set, up to the next signal or the end of the track.
/// An intermediate signal of <see cref="BlockPlanner" /> is a next signal too.
/// Routes into a spur are left out. A route counts as diverging if it runs over the diverging leg of a switch, see <see cref="Turnout" />.
/// </summary>
internal static class SignalReach
{
    /// <returns>One entry for each signal of the plan, in its order.</returns>
    public static RouteReach[] Of(SignalPlan plan)
    {
        var layout = plan.Map.Layout;
        var signalled = new HashSet<(int, int)>(plan.Signals.Where(s => s.Switch >= 0).Select(s => (s.Switch, s.Port)));
        var next = plan.Signals.Select(_ => new HashSet<(bool Diverging, (int, int) Signal)>()).ToArray();
        var entry = new bool[plan.Signals.Count];

        // The branches of a switch are too short to count as a station's track: the switch leading into a station is passed on the open line.
        var legs = new HashSet<int>(layout.Switches.SelectMany(s => s.Ports.Skip(1)).Select(p => p.Track));
        var reaches = plan.Signals.Select((signal, i) =>
                          {
                              var reach = RouteReach.None;
                              var passed = new HashSet<int>();
                              // Without a switch ahead there is one way, to the end of the track.
                              if (signal.Switch < 0) reach = RouteReach.Straight;
                              else Follow(layout, plan.Map, signalled, (signal.Switch, signal.Port), false, [], [], next[i], passed, ref reach);
                              entry[i] = passed.Any(t => plan.Map.Tracks[t].InStation && !legs.Contains(t));

                              // A mast with one route has no diverging aspects in DV Signals, so it treats every route as straight.
                              if (OneRoute(signal)) reach = (RouteReach)(((int)reach | ((int)reach >> 2)) & (int)RouteReach.AnyStraight);

                              return reach;
                          })
                          .ToArray();

        // A route over a stretch with intermediate signals has one of those as its next signal. It never shows diverging or
        // restricting, and is never the last of its line, so nothing further on changes what can be shown before it.
        var blocked = new HashSet<(int, int)>(BlockPlanner.Plan(plan).Lines.Select(l => (plan.Signals[l.Home].Switch, plan.Signals[l.Home].Port)));
        foreach (var ends in next) ends.RemoveWhere(n => blocked.Contains(n.Signal));

        // Which of the next signals can show a diverging route is known only now that every signal has its routes.
        var diverging = new HashSet<(int, int)>(plan.Signals
            .Where((_, i) => (reaches[i] & (RouteReach.Diverging | RouteReach.DivergingToSignal)) != 0)
            .Select(s => (s.Switch, s.Port)));

        var announced = plan.Signals.Select((signal, i) =>
                            {
                                var reach = reaches[i];
                                foreach (var (turned, at) in next[i])
                                {
                                    if (!diverging.Contains(at)) continue;
                                    reach |= turned && !OneRoute(signal)
                                        ? RouteReach.DivergingToDiverging
                                        : RouteReach.StraightToDiverging;
                                }

                                return reach;
                            })
                            .ToArray();

        // And one further back, which of them can say so.
        var ahead = new HashSet<(int, int)>(plan.Signals
            .Where((_, i) => (announced[i] & RouteReach.StraightToDiverging) != 0)
            .Select(s => (s.Switch, s.Port)));

        // Signals at a station, and those in front of one: their routes reach its tracks, past the switches, before another signal.
        var restricting = plan.Signals.Select((signal, i) => entry[i] || SignalNames.Station(plan, signal) != null).ToArray();
        var restrictingAt = new HashSet<(int, int)>(plan.Signals.Where((_, i) => restricting[i]).Select(s => (s.Switch, s.Port)));
        for (var i = 0; i < announced.Length; i++)
        {
            foreach (var (turned, at) in next[i])
            {
                if (!restrictingAt.Contains(at)) continue;
                announced[i] |= turned && !OneRoute(plan.Signals[i])
                    ? RouteReach.DivergingToRestricting
                    : RouteReach.StraightToRestricting;
            }
        }

        var restrictingAhead = new HashSet<(int, int)>(plan.Signals
            .Where((_, i) => (announced[i] & RouteReach.StraightToRestricting) != 0)
            .Select(s => (s.Switch, s.Port)));

        return plan.Signals.Select((signal, i) =>
                   {
                       var reach = announced[i];
                       if (next[i].Any(n => (!n.Diverging || OneRoute(signal)) && restrictingAhead.Contains(n.Signal)))
                           reach |= RouteReach.AheadRestricting;
                       if (next[i].Any(n => (!n.Diverging || OneRoute(signal)) && ahead.Contains(n.Signal)))
                           reach |= RouteReach.AheadDiverging;

                       if (restricting[i]) reach |= RouteReach.Restricting;
                       return reach;
                   })
                   .ToArray();
    }

    /// <summary>What the distant of a signal can show.</summary>
    public static RouteReach OfDistant(RouteReach home)
    {
        var reach = RouteReach.Distant;
        if ((home & RouteReach.Straight) != 0) reach |= RouteReach.DistantClear;
        if ((home & RouteReach.Diverging) != 0) reach |= RouteReach.DistantDiverging;
        if ((home & RouteReach.Restricting) != 0) reach |= RouteReach.DistantRestricting;
        return reach;
    }

    private static bool OneRoute(PlannedSignal signal) => !signal.Dwarf && signal.Routes == 1;

    /// <summary>A train moves towards a switch and arrives through one of its sides.</summary>
    private static void Follow(TrackLayout layout, StationMap map, HashSet<(int, int)> signalled, (int Switch, int Port) at, bool diverging,
                               HashSet<(int, int, bool)> seen, HashSet<(int, int, bool)> path,
                               HashSet<(bool, (int, int))> ends, HashSet<int> passed, ref RouteReach reach)
    {
        var key = (at.Switch, at.Port, diverging);

        // A loop without a signal never reaches the end of the track, which DV Signals shows as clear.
        if (path.Contains(key)) reach |= Kind(diverging, true);
        if (!seen.Add(key)) return;
        path.Add(key);

        var ports = layout.Switches[at.Switch].Ports;
        for (var exit = 0; exit < ports.Length; exit++)
        {
            // Trains pass a switch between the single track and one leg.
            if ((at.Port == 0) == (exit == 0)) continue;

            var leg = ports[at.Port == 0 ? exit : at.Port].Track;
            var turned = diverging || !Turnout.IsThrough(layout.Tracks[leg].Name);
            var way = new HashSet<int>();
            var next = End(layout, ports[exit], way);

            // A route into a spur only ever shows stop, so it asks for nothing of the signal.
            if (way.Any(map.IsSpur)) continue;
            passed.UnionWith(way);

            if (next.Switch < 0) reach |= Kind(turned, false);
            else if (signalled.Contains((next.Switch, next.Port)))
            {
                reach |= Kind(turned, true);
                ends.Add((turned, (next.Switch, next.Port)));
            }
            else Follow(layout, map, signalled, (next.Switch, next.Port), turned, seen, path, ends, passed, ref reach);
        }

        path.Remove(key);
    }

    private static RouteReach Kind(bool diverging, bool toSignal)
    {
        var kind = diverging ? RouteReach.Diverging : RouteReach.Straight;
        if (toSignal) kind |= diverging ? RouteReach.DivergingToSignal : RouteReach.StraightToSignal;
        return kind;
    }

    /// <summary>Follows the track away from a switch to the next switch, or to the end of the line.</summary>
    /// <param name="passed">Gets every track on the way.</param>
    private static Connection End(TrackLayout layout, (int Track, bool Start) from, HashSet<int> passed)
    {
        var (track, fromStart) = from;
        var visited = new HashSet<int>();

        while (visited.Add(track))
        {
            passed.Add(track);
            var next = fromStart ? layout.Tracks[track].End : layout.Tracks[track].Start;
            if (next.Switch >= 0 || next.Track < 0) return next;
            (track, fromStart) = (next.Track, next.TrackStart);
        }

        return Connection.DeadEnd;
    }
}
