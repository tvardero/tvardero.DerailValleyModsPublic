namespace tvardero.USSignals;

/// <summary>
/// The signal models a rulebook can define, under the same names in lower case. Masts and dwarfs by their number of heads.
/// Intermediate and distant signals are grouped apart in a rulebook.
/// </summary>
internal enum SignalType
{
    Mast1,
    Mast2,
    Mast3,
    Dwarf1,
    Dwarf2,
    Dwarf3,
}

/// <summary>The role of a signal, which rulebooks group their models by.</summary>
internal enum SignalGroup
{
    ControlPoint,
    Intermediate,
    Distant,
}

internal static class SignalTypes
{
    public static bool IsDwarf(this SignalType type) => type is SignalType.Dwarf1 or SignalType.Dwarf2 or SignalType.Dwarf3;

    public static int Heads(this SignalType type) => type switch
    {
        SignalType.Mast3 or SignalType.Dwarf3 => 3,
        SignalType.Mast2 or SignalType.Dwarf2 => 2,
        _ => 1,
    };

    public static string Key(this SignalType type) => type.ToString().ToLowerInvariant();
}
