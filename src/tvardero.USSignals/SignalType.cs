using tvardero.USSignals.Placement;

namespace tvardero.USSignals;

/// <summary>A rulebook has a set of aspects for each of these, under the same name with a small first letter.</summary>
internal enum SignalType
{
    // Control points are the signals at switches. Intermediate and distant signals will have types of their own.
    ControlPoint1,
    ControlPoint2,
    ControlPoint3,
    Dwarf1,
    Dwarf2,
}

internal static class SignalTypes
{
    /// <summary>The types <see cref="Decide" /> can give, which a rulebook must therefore have.</summary>
    public static readonly SignalType[] InUse = [SignalType.ControlPoint1, SignalType.ControlPoint2, SignalType.Dwarf1, SignalType.Dwarf2];

    /// <summary>
    /// How many heads a signal gets for its routes. A stand-in until it is decided from track speeds, diverging routes and other
    /// data.
    /// </summary>
    public static SignalType Decide(RouteReach reach, bool dwarf)
    {
        // The second head is for diverging routes. A dwarf with no other routes does without the top one.
        var diverging = (reach & (RouteReach.Diverging | RouteReach.DivergingToSignal)) != 0;
        var straight = (reach & RouteReach.AnyStraight) != 0;

        if (dwarf) return diverging && straight ? SignalType.Dwarf2 : SignalType.Dwarf1;
        return diverging ? SignalType.ControlPoint2 : SignalType.ControlPoint1;
    }

    /// <summary>The type with one head more, of the same kind, or null for the biggest.</summary>
    public static SignalType? Bigger(this SignalType type) => type switch
    {
        SignalType.ControlPoint1 => SignalType.ControlPoint2,
        SignalType.ControlPoint2 => SignalType.ControlPoint3,
        SignalType.Dwarf1 => SignalType.Dwarf2,
        _ => null,
    };

    public static int Heads(this SignalType type) => type switch
    {
        SignalType.ControlPoint3 => 3,
        SignalType.ControlPoint2 or SignalType.Dwarf2 => 2,
        _ => 1,
    };

    public static string Key(this SignalType type) => char.ToLowerInvariant(type.ToString()[0]) + type.ToString().Substring(1);
}
