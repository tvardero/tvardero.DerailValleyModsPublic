using System.Globalization;
using System.Text;

namespace tvardero.USSignals.Placement;

/// <summary>Writes a placement as JSON, to answer questions about it without the game.</summary>
internal static class PlacementDump
{
    /// <summary>Metres between the points a track is written with, enough to draw it on a map.</summary>
    private const double POINT_SPACING = 10.0;

    /// <param name="plan">The placement.</param>
    /// <param name="gameName">The name DV Signals gave a signal, by its index in the plan.</param>
    public static string ToJson(SignalPlan plan, Func<int, string?> gameName)
    {
        var layout = plan.Map.Layout;
        // The numbers the signals were placed with, which for a multiplayer client are the host's.
        var variables = typeof(SignalPlacementVariables)
            .GetProperties()
            .Where(v => v.CanWrite)
            .Select(v => $"{Quote(char.ToLowerInvariant(v.Name[0]) + v.Name.Substring(1))}: "
                         + Convert.ToString(v.GetValue(plan.Map.Variables), CultureInfo.InvariantCulture)!.ToLowerInvariant());
        var json = new StringBuilder($"{{\n\"variables\": {{{string.Join(", ", variables)}}},\n\"signals\": [\n");
        var names = SignalNames.Of(plan);
        var reach = SignalReach.Of(plan);

        for (var i = 0; i < plan.Signals.Count; i++)
        {
            var signal = plan.Signals[i];
            var points = layout.Tracks[signal.Track].Points;
            var p = points[signal.Point];
            var before = points[Math.Max(signal.Point - 1, 0)];
            var after = points[Math.Min(signal.Point + 1, points.Length - 1)];
            var (ax, az) = (after.X - before.X, after.Z - before.Z);
            if (!signal.AwayIsForward) (ax, az) = (-ax, -az);
            var size = Math.Max(Math.Sqrt(ax * ax + az * az), 1e-9);
            var (x, z) = (p.X - az / size * signal.Offset, p.Z + ax / size * signal.Offset);

            // Compass heading of the trains the signal is for: they run towards the switch.
            var heading = (Math.Atan2(-ax, -az) * 180.0 / Math.PI + 360.0) % 360.0;
            var station = plan.Map.Tracks[signal.Track].Station ?? "";
            var junction = signal.Switch < 0 ? null : layout.Switches[signal.Switch].Name;

            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"name\": {Quote(names[i])}, ")
                .Append($"\"gameName\": {Quote(gameName(i))}, ")
                .Append($"\"kind\": {Quote(signal.Dwarf ? "dwarf" : "mast")}, ")
                .Append($"\"kindReason\": {Quote(signal.KindReason)}, \"lastResort\": {(signal.LastResort ? "true" : "false")}, ")
                .Append($"\"heads\": {signal.Routes}, ")
                .Append($"\"restricting\": {(reach[i].HasFlag(RouteReach.Restricting) ? "true" : "false")}, ")
                .Append($"\"station\": {Quote(station)}, \"track\": {Quote(signal.Governs)}, ")
                .Append($"\"standsBy\": {Quote(layout.Tracks[signal.Track].Name)}, ")
                .Append($"\"junction\": {Quote(junction)}, \"port\": {signal.Port}, ")
                .Append($"\"x\": {Number(x)}, \"y\": {Number(p.Y)}, \"z\": {Number(z)}, \"heading\": {Number(heading)}, ")
                .Append($"\"rule\": {Quote(signal.Rule)}}}");
        }

        json.Append("\n],\n\"skipped\": [\n");

        for (var i = 0; i < plan.Skipped.Count; i++)
        {
            var skipped = plan.Skipped[i];
            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"track\": {Quote(skipped.Track)}, ")
                .Append($"\"x\": {Number(skipped.At.X)}, \"y\": {Number(skipped.At.Y)}, \"z\": {Number(skipped.At.Z)}, ")
                .Append($"\"reason\": {Quote(skipped.Reason)}}}");
        }

        var blocks = BlockPlanner.Plan(plan);
        var others = blocks.Distants.Select(d => (Kind: "distant", Name: names[d.Home], d.Track, d.Point))
                           .Concat(blocks.Lines.SelectMany(l => l.Signals.Select(s =>
                               (Kind: "intermediate", Name: $"{l.Origin} {s.Number}", s.Track, s.Point))))
                           .ToList();
        json.Append("\n],\n\"blockSignals\": [\n");

        for (var i = 0; i < others.Count; i++)
        {
            var other = others[i];
            var p = layout.Tracks[other.Track].Points[other.Point];
            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"kind\": {Quote(other.Kind)}, \"name\": {Quote(other.Name)}, ")
                .Append($"\"x\": {Number(p.X)}, \"z\": {Number(p.Z)}}}");
        }

        json.Append("\n],\n\"tracks\": [\n");

        for (var i = 0; i < layout.Tracks.Count; i++)
        {
            var track = layout.Tracks[i];
            var info = plan.Map.Tracks[i];
            var middle = track.Points[track.Points.Length / 2];

            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"name\": {Quote(track.Name)}, \"category\": {Quote(info.Category.ToString())}, ")
                .Append($"\"station\": {Quote(info.Station)}, \"yard\": {Quote(info.Yard)}, \"post\": {info.Post}, ")
                .Append($"\"mainline\": {(info.Mainline ? "true" : "false")}, ")
                .Append($"\"x\": {Number(middle.X)}, \"z\": {Number(middle.Z)}, ")
                .Append($"\"points\": {Line(track.Points)}}}");
        }

        return json.Append("\n]\n}\n").ToString();
    }

    /// <summary>The track's line as [x, z] pairs, thinned out but with both ends.</summary>
    private static string Line(Point3[] points)
    {
        var line = new StringBuilder("[");
        var since = double.MaxValue;

        for (var i = 0; i < points.Length; i++)
        {
            if (i > 0) since += TrackLayout.Distance(points[i - 1], points[i]);
            if (since < POINT_SPACING && i < points.Length - 1) continue;

            line.Append(i == 0 ? "" : ",").Append($"[{Number(points[i].X)},{Number(points[i].Z)}]");
            since = 0.0;
        }

        return line.Append(']').ToString();
    }

    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Quote(string? text) =>
        text == null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
