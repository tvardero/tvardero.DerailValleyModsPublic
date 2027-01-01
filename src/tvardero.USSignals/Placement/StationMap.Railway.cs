using System.Globalization;
using System.Text.RegularExpressions;

namespace tvardero.USSignals.Placement;

// What else is known about the railway besides the category, station and post of each track.
internal sealed partial class StationMap
{
    /// <summary>How far from its track the place of a rural platform may be.</summary>
    private const double PLATFORM_REACH = 15.0;

    /// <summary>A track id of the game, such as "HB-F1LP" for "[Y]_[HB]_[F-01-LP]".</summary>
    private static readonly Regex TrackId = new(@"^(?<station>\w+)-(?<yard>[A-Z])(?<number>\d+)(?<use>[A-Z]+)$");

    /// <summary>Passenger platforms besides those the game names.</summary>
    private readonly HashSet<int> _platforms = [];

    /// <summary>The places where each track crosses another without a switch.</summary>
    public ILookup<int, Crossing> Crossings { get; private set; } = null!;

    /// <summary>The stations that have yards.</summary>
    public HashSet<string> StationsWithYards { get; private set; } = [];

    /// <summary>A passenger platform, as the game names it or as one of the further ones given.</summary>
    public bool IsPlatform(int track) => _parsed[track].Usage == "LP" || _platforms.Contains(track);

    public bool IsSpur(int track) => Tracks[track].Category == TrackCategory.Spur;

    /// <summary>The bridge of a turntable.</summary>
    public bool IsTurntable(int track) => _parsed[track].Turntable;

    /// <summary>The station a switch is in, or null on the open line.</summary>
    public string? StationOfSwitch(int switchIndex) =>
        Layout.Switches[switchIndex].Ports.Select(p => Tracks[p.Track])
              .FirstOrDefault(t => t.InStation && t.Station != null)
              ?.Station;

    private void FindPlatforms(string platforms)
    {
        foreach (var platform in platforms.Split([';'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (TrackId.Match(platform) is { Success: true } id)
            {
                var name = $"[Y]_[{id.Groups["station"]}]_[{id.Groups["yard"]}-{int.Parse(id.Groups["number"].Value):00}-{id.Groups["use"]}]";
                for (var t = 0; t < _count; t++)
                    if (Layout.Tracks[t].Name == name) _platforms.Add(t);
                continue;
            }

            var xyz = platform.Split(',');
            if (xyz.Length != 3) continue;
            var at = new Point3(Number(xyz[0]), Number(xyz[1]), Number(xyz[2]));

            var nearest = -1;
            var distance = PLATFORM_REACH;
            for (var t = 0; t < _count; t++)
            foreach (var point in Layout.Tracks[t].Points)
            {
                if (TrackLayout.Distance(point, at) is var d && d < distance) (nearest, distance) = (t, d);
            }

            if (nearest >= 0) _platforms.Add(nearest);
        }

        static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);
    }
}
