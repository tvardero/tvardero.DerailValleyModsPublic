using tvardero.USSignals.Placement;

namespace tvardero.USSignals;

/// <summary>A rulebook has a set of aspects for each of these, under the same name in lower case.</summary>
internal enum SignalType
{
    Mast1,
    Mast2,
    Mast3,
    Dwarf1,
    Dwarf2,
}

internal static class SignalTypes
{
    /// <summary>The types <see cref="Decide" /> can give, which a rulebook must therefore have.</summary>
    public static readonly SignalType[] InUse = [SignalType.Mast1, SignalType.Mast2, SignalType.Dwarf1, SignalType.Dwarf2];

    /// <summary>
    /// How many heads a signal gets. A stand-in until it is decided from track speeds, diverging routes and other data. It is
    /// decided before the rulebook is looked at, so a rulebook never adds or removes a head.
    /// </summary>
    public static SignalType Decide(RouteReach reach, RestrictingAspect restricting, bool dwarf)
    {
        // A yellow restricting needs a head of its own under the approach yellow.
        var yellow = restricting is RestrictingAspect.Yellow or RestrictingAspect.FlashingYellow;
        // The second head is for diverging routes. A dwarf with no other routes does without the top one.
        var diverging = (reach & (RouteReach.Diverging | RouteReach.DivergingToSignal)) != 0;
        var straight = (reach & RouteReach.AnyStraight) != 0;
        var two = yellow || (diverging && (straight || !dwarf));

        return dwarf
            ? two ? SignalType.Dwarf2 : SignalType.Dwarf1
            : two ? SignalType.Mast2 : SignalType.Mast1;
    }

    public static int Heads(this SignalType type) => type switch
    {
        SignalType.Mast3 => 3,
        SignalType.Mast2 or SignalType.Dwarf2 => 2,
        _ => 1,
    };

    public static string Key(this SignalType type) => type.ToString().ToLowerInvariant();
}
