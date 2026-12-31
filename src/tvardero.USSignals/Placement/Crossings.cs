namespace tvardero.USSignals.Placement;

/// <summary>Where one track crosses another at the same level, without a switch.</summary>
/// <param name="Distance">How far from the start of the track.</param>
internal readonly record struct Crossing(int Track, double Distance, int Other, Point3 At);

internal static class Crossings
{
    private const double CELL = 20.0;

    /// <summary>Tracks farther apart in height than this cross on a bridge.</summary>
    private const double SAME_LEVEL = 2.0;

    /// <summary>Tracks that meet this near the end of one are joined there, and do not cross.</summary>
    private const double JOINT = 0.5;

    public static List<Crossing> Find(TrackLayout layout)
    {
        var grid = new Dictionary<(int X, int Z), List<(int Track, int Point)>>();
        var along = new double[layout.Tracks.Count][];
        for (var t = 0; t < layout.Tracks.Count; t++)
        {
            var points = layout.Tracks[t].Points;
            along[t] = new double[points.Length];
            for (var i = 0; i + 1 < points.Length; i++)
            {
                along[t][i + 1] = along[t][i] + TrackLayout.Distance(points[i], points[i + 1]);
                foreach (var key in new[] { Cell(points[i]), Cell(points[i + 1]) }.Distinct())
                {
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = [];
                    list.Add((t, i));
                }
            }
        }

        var found = new Dictionary<(int, int, long, long), (int A, double AtA, int B, double AtB, Point3 At)>();
        foreach (var cell in grid.Values)
        {
            foreach (var (a, i) in cell)
            foreach (var (b, j) in cell)
            {
                if (a >= b) continue;

                var (p, q) = (layout.Tracks[a].Points[i], layout.Tracks[a].Points[i + 1]);
                var (r, s) = (layout.Tracks[b].Points[j], layout.Tracks[b].Points[j + 1]);
                var (dx, dz) = (q.X - p.X, q.Z - p.Z);
                var (ex, ez) = (s.X - r.X, s.Z - r.Z);
                var cross = dx * ez - dz * ex;
                if (Math.Abs(cross) < 1e-9) continue;

                var u = ((r.X - p.X) * ez - (r.Z - p.Z) * ex) / cross;
                var v = ((r.X - p.X) * dz - (r.Z - p.Z) * dx) / cross;
                if (u < 0 || u >= 1 || v < 0 || v >= 1) continue;
                if (Math.Abs(p.Y + u * (q.Y - p.Y) - r.Y - v * (s.Y - r.Y)) > SAME_LEVEL) continue;

                var atA = along[a][i] + u * (along[a][i + 1] - along[a][i]);
                var atB = along[b][j] + v * (along[b][j + 1] - along[b][j]);
                if (Math.Min(atA, along[a].Last() - atA) < JOINT || Math.Min(atB, along[b].Last() - atB) < JOINT) continue;

                var at = new Point3(p.X + u * dx, p.Y + u * (q.Y - p.Y), p.Z + u * dz);
                found[(a, b, (long)Math.Round(at.X), (long)Math.Round(at.Z))] = (a, atA, b, atB, at);
            }
        }

        return found.Values.SelectMany(c => new[] { new Crossing(c.A, c.AtA, c.B, c.At), new Crossing(c.B, c.AtB, c.A, c.At) })
                    .ToList();

        static (int X, int Z) Cell(Point3 p) => ((int)Math.Floor(p.X / CELL), (int)Math.Floor(p.Z / CELL));
    }
}
