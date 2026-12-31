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
}

internal static class Indications
{
    private static readonly Indication[] All = (Indication[])Enum.GetValues(typeof(Indication));

    /// <summary>Whether a signal with these routes can ever show the indication.</summary>
    public static bool Possible(this RouteReach reach, Indication indication) => indication switch
    {
        Indication.Approach => (reach & RouteReach.Straight) != 0,
        Indication.Clear => (reach & RouteReach.StraightToSignal) != 0,
        Indication.DivergingApproach => (reach & RouteReach.Diverging) != 0,
        Indication.DivergingClear => (reach & RouteReach.DivergingToSignal) != 0,
        Indication.ApproachDiverging => (reach & RouteReach.StraightToDiverging) != 0,
        Indication.DivergingApproachDiverging => (reach & RouteReach.DivergingToDiverging) != 0,
        Indication.Restricting => (reach & RouteReach.Restricting) != 0,
        _ => true, // any signal can be a stop
    };

    public static IEnumerable<Indication> PossibleOnes(this RouteReach reach) => All.Where(i => reach.Possible(i));

    /// <summary>
    /// The indication a signal shows for the one asked for. They differ only if <see cref="RouteReach" /> is wrong about the
    /// signal, and then it must not ask for a lamp that is not there, nor show anything less restrictive.
    /// </summary>
    public static Indication Fit(this RouteReach reach, Indication indication)
    {
        if (reach.Possible(indication)) return indication;
        var lower = indication switch
        {
            Indication.Clear or Indication.ApproachDiverging => Indication.Approach,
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
}

internal readonly record struct HeadState(HeadColour Colour, bool Flashing = false);
