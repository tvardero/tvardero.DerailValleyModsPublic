namespace tvardero.USSignals.Placement;

/// <summary>The names players see when pointing at a signal, and that the placement dump writes.</summary>
internal static class SignalNames
{
    /// <returns>A unique name for every signal of the plan, in its order.</returns>
    public static string[] Of(TrackLayout layout, SignalPlan plan)
    {
        var used = new HashSet<string>();
        return plan.Signals.Select(signal =>
                   {
                       var (station, track) = Split(signal.Governs);
                       var name = $"{station} {track} at {layout.Switches[signal.Switch].Name}".Trim();
                       var unique = name;
                       for (var n = 2; !used.Add(unique); n++) unique = $"{name} #{n}";
                       return unique;
                   })
                   .ToArray();
    }

    /// <summary>Yard track names look like "[Y]_[HB]_[B-04-O]".</summary>
    public static (string Station, string Track) Split(string name)
    {
        var parts = name.Split('[', ']');
        return name.StartsWith("[Y]") && parts.Length >= 6 ? (parts[3], parts[5]) : ("", name);
    }
}
