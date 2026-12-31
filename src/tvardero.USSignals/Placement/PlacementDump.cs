using System.Globalization;
using System.Text;

namespace tvardero.USSignals.Placement;

/// <summary>Writes a placement as JSON, to answer questions about it without the game.</summary>
internal static class PlacementDump
{
    /// <param name="layout">The railway the plan was made for.</param>
    /// <param name="plan">The placement.</param>
    /// <param name="gameName">The name DV Signals gave a signal, by its index in the plan.</param>
    public static string ToJson(TrackLayout layout, SignalPlan plan, Func<int, string?> gameName)
    {
        var json = new StringBuilder("{\n\"signals\": [\n");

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
            var (x, z) = (p.X - az / size * SignalPlanner.SIGNAL_OFFSET, p.Z + ax / size * SignalPlanner.SIGNAL_OFFSET);

            // Compass heading of the trains the signal is for: they run towards the switch.
            var heading = (Math.Atan2(-ax, -az) * 180.0 / Math.PI + 360.0) % 360.0;
            var (station, yardTrack) = Split(signal.Governs);
            var junction = layout.Switches[signal.Switch].Name;

            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"name\": {Quote($"{station} {yardTrack} at {junction}".Trim())}, ")
                .Append($"\"gameName\": {Quote(gameName(i))}, ")
                .Append($"\"kind\": {Quote(signal.Dwarf ? "dwarf" : "mast")}, ")
                .Append($"\"kindReason\": {Quote(signal.KindReason)}, \"lastResort\": {(signal.LastResort ? "true" : "false")}, ")
                .Append($"\"heads\": {signal.Routes}, ")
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
            var sw = layout.Switches[skipped.Switch];
            var port = sw.Ports[skipped.Port];
            var points = layout.Tracks[port.Track].Points;
            var p = points[port.Start ? 0 : points.Length - 1];

            json.Append(i == 0 ? "" : ",\n").Append('{')
                .Append($"\"junction\": {Quote(sw.Name)}, \"port\": {skipped.Port}, \"track\": {Quote(skipped.Governs)}, ")
                .Append($"\"x\": {Number(p.X)}, \"y\": {Number(p.Y)}, \"z\": {Number(p.Z)}, ")
                .Append($"\"reason\": {Quote(skipped.Reason)}}}");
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
                .Append($"\"x\": {Number(middle.X)}, \"z\": {Number(middle.Z)}}}");
        }

        return json.Append("\n]\n}\n").ToString();
    }

    /// <summary>Yard track names look like "[Y]_[HB]_[B-04-O]".</summary>
    private static (string Station, string Track) Split(string name)
    {
        var parts = name.Split('[', ']');
        return name.StartsWith("[Y]") && parts.Length >= 6 ? (parts[3], parts[5]) : ("", name);
    }

    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

    private static string Quote(string? text) =>
        text == null ? "null" : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
