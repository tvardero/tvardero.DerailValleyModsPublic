namespace tvardero.USSignals.Placement;

/// <summary>A point of a track's bezier curve with its two handles, as places in the world.</summary>
internal readonly record struct CurvePoint(Point3 Position, Point3 Handle1, Point3 Handle2);

/// <summary>The highest posted speed along a track, worked out as the community map does for its speed signs.</summary>
internal static class TrackSpeed
{
    private const int SAMPLES = 80;
    private const int YARD_SPEED = 50;

    private static readonly (double Below, int Speed)[] Limits =
    [
        (50, 10), (70, 20), (95, 30), (130, 40), (170, 50), (230, 60), (360, 70), (700, 80), (900, 90), (1200, 100),
    ];

    public static int Of(string name, IReadOnlyList<CurvePoint> curve)
    {
        if (name.StartsWith("[Y]") && name.Contains("Abandoned")) return 0;

        var highest = 0;
        for (var k = 0; k + 1 < curve.Count; k++)
        {
            var (a, b, c, d) = (curve[k].Position, curve[k].Handle2, curve[k + 1].Handle1, curve[k + 1].Position);
            var sum = 0.0;
            var count = 0;
            for (var i = 0; i < SAMPLES; i++)
            {
                var t = (double)i / SAMPLES;
                var u = 1 - t;
                double First(double pa, double pb, double pc, double pd) => 3 * u * u * (pb - pa) + 6 * u * t * (pc - pb) + 3 * t * t * (pd - pc);
                double Second(double pa, double pb, double pc, double pd) => 6 * u * (pc - 2 * pb + pa) + 6 * t * (pd - 2 * pc + pb);

                var (vx, vy, vz) = (First(a.X, b.X, c.X, d.X), First(a.Y, b.Y, c.Y, d.Y), First(a.Z, b.Z, c.Z, d.Z));
                var (wx, wy, wz) = (Second(a.X, b.X, c.X, d.X), Second(a.Y, b.Y, c.Y, d.Y), Second(a.Z, b.Z, c.Z, d.Z));
                var (x, y, z) = (vy * wz - vz * wy, vz * wx - vx * wz, vx * wy - vy * wx);
                var speed = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                var curvature = Math.Sqrt(x * x + y * y + z * z) / (speed * speed * speed);
                if (double.IsNaN(curvature)) continue;
                sum += curvature;
                count++;
            }

            var mean = count == 0 ? double.NaN : sum / count;
            var radius = 1 / (mean > 0 || mean < 0 ? mean : 1e-8);
            var limit = 120;
            foreach (var (below, value) in Limits)
            {
                if (radius >= below) continue;
                limit = value;
                break;
            }

            highest = Math.Max(highest, limit);
        }

        var yard = name.StartsWith("[#]") || name.StartsWith("[Y]") || name.Contains("Turntable Track");
        return yard ? Math.Min(highest, YARD_SPEED) : highest;
    }
}
