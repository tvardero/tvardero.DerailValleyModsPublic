using System.Text.RegularExpressions;

namespace tvardero.USSignals.Placement;

/// <summary>
/// The ids players see when pointing at a signal, and that the placement dump writes: where the signal is, its track and the way
/// its trains run, such as "HB E1 east" or "P7 R10 north".
/// </summary>
internal static class SignalNames
{
    private static readonly Regex YardTrack = new(@"\[(?<yard>[A-Za-z]+)-0*(?<number>\d+)-[A-Za-z]+\]");
    private static readonly Regex Road = new(@"Road\s*(?<number>\w+)");
    private static readonly string[] Headings = ["north", "east", "south", "west"];

    /// <returns>A unique id for every signal of the plan, in its order.</returns>
    public static string[] Of(SignalPlan plan)
    {
        var layout = plan.Map.Layout;
        var used = new HashSet<string>();
        return plan.Signals.Select(signal =>
                   {
                       var name = $"{Place(plan, signal)} {Track(signal.Governs)} {Heading(layout, signal)}";
                       var unique = name;
                       for (var n = 2; !used.Add(unique); n++) unique = $"{name} {n}";
                       return unique;
                   })
                   .ToArray();
    }

    /// <summary>The station the signal is at, or null for the signals of posts and of the open line.</summary>
    public static string? Station(SignalPlan plan, PlannedSignal signal)
    {
        var info = plan.Map.Tracks[signal.Track];
        if (info.Station != null || info.Post >= 0 || signal.Switch < 0) return info.Station;

        // A switch of a station, on a track that is not part of it.
        return plan.Map.Tracks[plan.Map.Layout.Switches[signal.Switch].Ports[0].Track].Station;
    }

    /// <summary>The station, or the post, or "ML" on the open line.</summary>
    private static string Place(SignalPlan plan, PlannedSignal signal)
    {
        if (Station(plan, signal) is { } station) return station;

        var info = plan.Map.Tracks[signal.Track];
        if (info.Post >= 0) return $"P{info.Post + 1}";
        if (signal.Switch < 0) return "ML";

        // A switch of a post, on a track that is not part of it.
        var at = plan.Map.Tracks[plan.Map.Layout.Switches[signal.Switch].Ports[0].Track];
        return at.Post >= 0 ? $"P{at.Post + 1}" : "ML";
    }

    private static string Track(string name)
    {
        if (YardTrack.Match(name) is { Success: true } yard) return yard.Groups["yard"].Value + yard.Groups["number"].Value;
        if (name.Contains("[--]")) return "through";
        if (Road.Match(name) is { Success: true } road) return "R" + road.Groups["number"].Value;

        // Tracks of layout mods, such as "[#] HB_BypassA 24".
        var plain = name.Replace("[#]", "").Replace("[y]", "").Replace("_", " ").Replace("[", "").Replace("]", "");
        return plain.Trim();
    }

    /// <summary>The compass direction of the trains the signal is for: they run towards its switch.</summary>
    private static string Heading(TrackLayout layout, PlannedSignal signal)
    {
        var points = layout.Tracks[signal.Track].Points;
        var before = points[Math.Max(signal.Point - 1, 0)];
        var after = points[Math.Min(signal.Point + 1, points.Length - 1)];
        var (x, z) = (after.X - before.X, after.Z - before.Z);
        if (signal.AwayIsForward) (x, z) = (-x, -z);
        var degrees = (Math.Atan2(x, z) * 180.0 / Math.PI + 360.0) % 360.0;
        return Headings[(int)Math.Round(degrees / 90.0) % 4];
    }
}
