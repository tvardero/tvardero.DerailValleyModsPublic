using UnityEngine;
using UnityEngine.Rendering;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// Rust on the painted metal of one signal: soft see-through decals along edges and seams, more of them near the base, some
/// with a streak running down. The seed decides where they go.
/// </summary>
internal sealed class Rust(ModelLibrary models, int patches)
{
    private const float LIFT = 0.0015f;
    private const int VARIANTS = 4;           // columns of the texture atlas
    private const float SHARP_EDGE = 0.86f;   // cosine between face normals
    private const float STREAK_CHANCE = 0.6f;

    private GameObject? _decals;
    private int _seed;

    public void Remove()
    {
        if (_decals == null) return;
        Object.Destroy(_decals.GetComponent<MeshFilter>().sharedMesh);
        Object.Destroy(_decals);
        _decals = null;
    }

    public void Apply(GameObject signal, int seed)
    {
        if (_decals != null && seed == _seed) return;
        Remove();
        _seed = seed;
        _decals = Build(signal.transform, new System.Random(seed));
    }

    private GameObject Build(Transform signal, System.Random random)
    {
        var surface = CollectSurface(signal);
        var edges = CollectEdges(surface);
        var total = edges.Sum(e => e.Weight);

        var mesh = new Decals();

        for (var patch = 0; patch < patches && edges.Count > 0; patch++)
        {
            // A random point on the sharp edges, where paint fails first.
            var at = Next(random) * total;
            var edge = edges[edges.Count - 1];
            foreach (var e in edges)
            {
                if ((at -= e.Weight) > 0f) continue;
                edge = e;
                break;
            }

            var triangle = edge.Face;
            var normal = triangle.Normal;
            var radius = Mathf.Lerp(0.012f, 0.045f, Next(random));

            // A little way in from the edge, so that most of the patch lies on the face.
            var onEdge = Vector3.Lerp(edge.A, edge.B, Next(random));
            var inward = Vector3.ProjectOnPlane(edge.Opposite - onEdge, edge.B - edge.A);
            var center = onEdge + Vector3.ClampMagnitude(inward, radius * 0.35f);

            var near = surface.Where(t => Vector3.Dot(t.Normal, normal) > 0.5f && t.Bounds.SqrDistance(center) < 0.07f)
                              .ToList();

            // Turned at random.
            var side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            side = Quaternion.AngleAxis(Next(random) * 360f, normal) * side;
            var other = Vector3.Cross(normal, side);
            var column = random.Next(VARIANTS);
            mesh.Add(near, normal, center - (side + other) * radius, side * (radius * 2f), other * (radius * 2f), 5, 5,
                     (u, v) => new Vector2((column + u) / VARIANTS, 0.5f + v * 0.5f));

            if (Mathf.Abs(normal.y) > 0.35f || Next(random) > STREAK_CHANCE) continue;

            var down = Vector3.ProjectOnPlane(Vector3.down, normal).normalized;
            var across = Vector3.Cross(down, normal);
            var width = radius * 1.3f;
            var length = Mathf.Lerp(0.07f, 0.24f, Next(random));
            var streak = random.Next(VARIANTS);
            mesh.Add(near, normal, center - across * (width * 0.5f), across * width, down * length, 4, 8,
                     (u, v) => new Vector2((streak + u) / VARIANTS, 0.5f - v * 0.5f));
        }

        var decals = new GameObject("Rust");
        decals.transform.SetParent(signal, false);
        decals.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh();
        var renderer = decals.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = models.GetMaterial("Rust");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return decals;
    }

    /// <summary>Edges where two faces meet at an angle, weighted by length, with extra weight near the ground.</summary>
    private static List<Edge> CollectEdges(List<Triangle> surface)
    {
        var shared = new Dictionary<(Vector3Int, Vector3Int), List<Edge>>();

        foreach (var t in surface)
        {
            Add(t.A, t.B, t.C, t);
            Add(t.B, t.C, t.A, t);
            Add(t.C, t.A, t.B, t);
        }

        return shared.Values
                     .Where(list => list.Count == 1 || list.Any(e => Vector3.Dot(e.Face.Normal, list[0].Face.Normal) < SHARP_EDGE))
                     .SelectMany(list => list)
                     .ToList();

        void Add(Vector3 a, Vector3 b, Vector3 opposite, Triangle face)
        {
            var from = Vector3Int.RoundToInt(a * 2000f);
            var to = Vector3Int.RoundToInt(b * 2000f);
            if (from == to) return;

            var key = (from.x, from.y, from.z).CompareTo((to.x, to.y, to.z)) < 0 ? (from, to) : (to, from);
            if (!shared.TryGetValue(key, out var list)) shared.Add(key, list = []);

            var height = (a.y + b.y) * 0.5f;
            var weight = Vector3.Distance(a, b) * (1f + 3f * Mathf.Clamp01(1f - height));
            list.Add(new Edge(a, b, opposite, face, weight));
        }
    }

    /// <summary>Triangles of the painted bodies, in the signal's own space. Undersides are left out.</summary>
    private static List<Triangle> CollectSurface(Transform signal)
    {
        var surface = new List<Triangle>();
        foreach (var filter in signal.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != "Body") continue;
            if (filter.GetComponent<MeshRenderer>().sharedMaterial.name is not ("SignalSteel" or "SignalBlack")) continue;

            var vertices = filter.sharedMesh.vertices
                                 .Select(v => signal.InverseTransformPoint(filter.transform.TransformPoint(v)))
                                 .ToArray();
            var indices = filter.sharedMesh.triangles;

            for (var i = 0; i < indices.Length; i += 3)
            {
                var triangle = new Triangle(vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]]);
                if (triangle.Area > 0f && triangle.Normal.y > -0.7f) surface.Add(triangle);
            }
        }

        return surface;
    }

    private static bool Project(List<Triangle> triangles, Vector3 point, Vector3 normal, out Vector3 hit)
    {
        const float above = 0.02f;
        var origin = point + normal * above;
        var direction = -normal;
        var best = above * 2f;
        hit = default;

        foreach (var t in triangles)
        {
            // Moller-Trumbore ray and triangle intersection.
            var e1 = t.B - t.A;
            var e2 = t.C - t.A;
            var p = Vector3.Cross(direction, e2);
            var determinant = Vector3.Dot(e1, p);
            if (Mathf.Abs(determinant) < 1e-10f) continue;

            var s = origin - t.A;
            var u = Vector3.Dot(s, p) / determinant;
            var q = Vector3.Cross(s, e1);
            var v = Vector3.Dot(direction, q) / determinant;
            var distance = Vector3.Dot(e2, q) / determinant;
            if (u < 0f || v < 0f || u + v > 1f || distance < 0f || distance >= best) continue;

            best = distance;
            hit = origin + direction * distance + t.Normal * LIFT;
        }

        return best < above * 2f;
    }

    private static float Next(System.Random random) => (float)random.NextDouble();

    /// <summary>Grids of decal vertices dropped onto the surface.</summary>
    private sealed class Decals
    {
        private readonly List<Vector3> _vertices = [];
        private readonly List<Vector2> _uvs = [];
        private readonly List<int> _indices = [];

        /// <param name="right">Full width of the grid. Cross of right and up must give the surface normal.</param>
        public void Add(List<Triangle> surface, Vector3 normal, Vector3 corner, Vector3 right, Vector3 up, int columns, int rows,
                        Func<float, float, Vector2> uv)
        {
            var first = _vertices.Count;
            var middle = corner + right * 0.5f + up * 0.5f;

            // Streaks start at their top, blotches in their middle.
            var anchor = rows > columns ? corner + right * 0.5f : middle;

            for (var row = 0; row <= rows; row++)
            for (var column = 0; column <= columns; column++)
            {
                var u = (float)column / columns;
                var v = (float)row / rows;
                var offset = corner + right * u + up * v - anchor;

                // Where a point would hang over an edge, pulls it towards the anchor.
                var point = anchor + normal * LIFT;
                for (var attempt = 0; attempt < 5; attempt++, offset *= 0.6f)
                {
                    if (!Project(surface, anchor + offset, normal, out var hit)) continue;
                    point = hit;
                    break;
                }

                _vertices.Add(point);
                _uvs.Add(uv(u, v));
            }

            for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                var a = first + row * (columns + 1) + column;
                var d = a + columns + 1;
                _indices.AddRange([a, a + 1, d + 1]);
                _indices.AddRange([a, d + 1, d]);
            }
        }

        public Mesh ToMesh()
        {
            var mesh = new Mesh { name = "Rust" };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    private readonly struct Edge(Vector3 a, Vector3 b, Vector3 opposite, Triangle face, float weight)
    {
        public readonly Vector3 A = a;
        public readonly Vector3 B = b;
        public readonly Vector3 Opposite = opposite;
        public readonly Triangle Face = face;
        public readonly float Weight = weight;
    }

    private readonly struct Triangle(Vector3 a, Vector3 b, Vector3 c)
    {
        public readonly Vector3 A = a;
        public readonly Vector3 B = b;
        public readonly Vector3 C = c;
        public readonly float Area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;

        // Vector3.normalized rounds tiny cross products to zero, hence the scale.
        public readonly Vector3 Normal = (Vector3.Cross(b - a, c - a) * 1e6f).normalized;

        public Bounds Bounds
        {
            get
            {
                var bounds = new Bounds(A, Vector3.zero);
                bounds.Encapsulate(B);
                bounds.Encapsulate(C);
                return bounds;
            }
        }
    }
}
