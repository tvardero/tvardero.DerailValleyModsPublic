using tvardero.USSignals.Placement;

namespace tvardero.USSignals;

/// <summary>What a signal tells the driver. Route signalling: it says which way the route goes, not how fast to run.</summary>
internal enum Indication
{
    Stop,
    Clear,
    Approach,
    DivergingClear,
    DivergingApproach,
    Restricting,

    /// <summary>The next signal is set for a diverging route, and the route at this one is straight.</summary>
    ApproachDiverging,

    /// <summary>The next signal is set for a diverging route, and so is this one.</summary>
    DivergingApproachDiverging,

    /// <summary>Only on distant signals: the next signal lets a train go straight.</summary>
    ApproachClear,

    /// <summary>The next signal is at restricting, and the route at this one is straight.</summary>
    ApproachRestricting,

    /// <summary>
    /// The signal after next asks for a stop. Only with four state block signalling, on an intermediate signal or in front of one.
    /// </summary>
    AdvanceApproach,

    /// <summary>Only on intermediate signals: the block is occupied. Pass at restricted speed after stopping.</summary>
    StopAndProceed,

    /// <summary>The next signal shows <see cref="ApproachDiverging" />, and the route at this one is straight.</summary>
    AdvanceApproachDiverging,

    /// <summary>The next signal is at restricting, and this one is set for a diverging route.</summary>
    DivergingApproachRestricting,

    /// <summary>The next signal shows <see cref="ApproachRestricting" />, and the route at this one is straight.</summary>
    AdvanceApproachRestricting,
}

internal static class Indications
{
    private static readonly Indication[] All = (Indication[])Enum.GetValues(typeof(Indication));

    /// <summary>Whether a signal with these routes can ever show the indication.</summary>
    public static bool Possible(this RouteReach reach, Indication indication) => (reach & RouteReach.Intermediate) != 0
        // An intermediate signal has no switches of its own, and what it asks for follows from the blocks ahead.
        ? indication switch
        {
            Indication.Clear or Indication.Approach or Indication.StopAndProceed => true,
            Indication.AdvanceApproach => (reach & RouteReach.FourState) != 0,
            Indication.ApproachDiverging => (reach & RouteReach.HomeDiverging) != 0,
            Indication.AdvanceApproachDiverging => (reach & RouteReach.AheadDiverging) != 0,
            Indication.ApproachRestricting => (reach & RouteReach.StraightToRestricting) != 0,
            Indication.AdvanceApproachRestricting => (reach & RouteReach.AheadRestricting) != 0,
            _ => false,
        }
        : (reach & RouteReach.Distant) != 0
        // A distant never shows stop: Approach is the most it asks for.
        ? indication switch
        {
            Indication.Approach => true,
            Indication.ApproachClear => (reach & RouteReach.DistantClear) != 0,
            Indication.ApproachDiverging => (reach & RouteReach.DistantDiverging) != 0,
            Indication.ApproachRestricting => (reach & RouteReach.DistantRestricting) != 0,
            _ => false,
        }
        : indication switch
    {
        Indication.Approach => (reach & RouteReach.Straight) != 0,
        Indication.Clear => (reach & RouteReach.StraightToSignal) != 0,
        Indication.DivergingApproach => (reach & RouteReach.Diverging) != 0,
        Indication.DivergingClear => (reach & RouteReach.DivergingToSignal) != 0,
        Indication.ApproachDiverging => (reach & RouteReach.StraightToDiverging) != 0,
        Indication.DivergingApproachDiverging => (reach & RouteReach.DivergingToDiverging) != 0,
        Indication.Restricting => (reach & RouteReach.Restricting) != 0,
        Indication.Stop => true, // any signal can be a stop
        Indication.AdvanceApproach => (reach & RouteReach.StraightToSignal) != 0,
        Indication.AdvanceApproachDiverging => (reach & RouteReach.AheadDiverging) != 0,
        Indication.ApproachRestricting => (reach & RouteReach.StraightToRestricting) != 0,
        Indication.DivergingApproachRestricting => (reach & RouteReach.DivergingToRestricting) != 0,
        Indication.AdvanceApproachRestricting => (reach & RouteReach.AheadRestricting) != 0,
        _ => false,
    };

    public static IEnumerable<Indication> PossibleOnes(this RouteReach reach) => All.Where(i => reach.Possible(i));

    /// <summary>
    /// The indication a signal shows for the one asked for. They differ only if <see cref="RouteReach" /> is wrong about the
    /// signal, and then it must not ask for a lamp that is not there, nor show anything less restrictive.
    /// </summary>
    public static Indication Fit(this RouteReach reach, Indication indication)
    {
        if (reach.Possible(indication)) return indication;
        if ((reach & RouteReach.Distant) != 0) return Indication.Approach;
        if (indication == Indication.AdvanceApproach) return reach.Fit(Indication.Approach);
        // It lets a train go on as clear does.
        if (indication == Indication.AdvanceApproachDiverging) return reach.Fit(Indication.Clear);
        if (indication == Indication.AdvanceApproachRestricting)
            return reach.Fit((reach & RouteReach.FourState) != 0 ? Indication.AdvanceApproach : Indication.Clear);
        if ((reach & RouteReach.Intermediate) != 0)
            return indication == Indication.Stop ? Indication.StopAndProceed : Indication.Approach;
        var lower = indication switch
        {
            Indication.Clear or Indication.ApproachDiverging => Indication.Approach,
            Indication.ApproachRestricting => Indication.Approach,
            Indication.DivergingApproachRestricting => Indication.DivergingApproach,
            Indication.DivergingClear or Indication.DivergingApproachDiverging => Indication.DivergingApproach,
            _ => Indication.Stop,
        };
        return reach.Fit(lower);
    }
}

/// <summary>Colour of one head. Each style shows these in its own way.</summary>
internal enum HeadColour
{
    Red,
    Yellow,
    Green,
    Lunar,

    /// <summary>Dark, which needs no lamp.</summary>
    Off,

    /// <summary>The lower right lamp of a PRR head alone. No colour of its own, and in PRR rulebooks only.</summary>
    Dot,
}

internal readonly record struct HeadState(HeadColour Colour, bool Flashing = false);
