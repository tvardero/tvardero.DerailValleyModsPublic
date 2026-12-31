namespace tvardero.USSignals.Placement;

/// <summary>Tells the straight leg of a switch from the diverging one. Use this wherever that matters.</summary>
internal static class Turnout
{
    /// <summary>
    /// Whether a track inside a switch is its straight leg. The game names these tracks "[track through]" and "[track diverging]".
    /// With the Double Track mod a number can follow, such as "[track through] 27".
    /// </summary>
    public static bool IsThrough(string trackName) => trackName.StartsWith("[track through]", StringComparison.Ordinal);
}
