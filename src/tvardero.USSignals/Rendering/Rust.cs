using UnityEngine;
using UnityEngine.Rendering;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// Small irregular rust patches laid on the painted metal of one signal. Real geometry just above the surface, so it needs no
/// transparent shader. The seed decides where they go.
/// </summary>
internal sealed class Rust(ModelLibrary models, int patches)
{
    private const int SPOKES = 10;
    private const float LIFT = 0.0015f;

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
        var total = surface.Sum(t => t.Area);

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();

        for (var patch = 0; patch < patches; patch++)
        {
            // A random point, evenly over the area.
            var at = Next(random) * total;
            var triangle = surface[surface.Count - 1];
            foreach (var t in surface)
            {
                if ((at -= t.Area) > 0f) continue;
                triangle = t;
                break;
            }

            var u = Mathf.Sqrt(Next(random));
            var v = Next(random);
            var center = triangle.A * (1f - u) + triangle.B * (u * (1f - v)) + triangle.C * (u * v);
            var normal = triangle.Normal;
            var radius = Mathf.Lerp(0.008f, 0.028f, Next(random));
            var side = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var other = Vector3.Cross(normal, side);
            var uvOffset = new Vector2(Next(random), Next(random));

            var near = surface.Where(t => Vector3.Dot(t.Normal, normal) > 0.5f && t.Bounds.SqrDistance(center) < radius * radius * 2f)
                              .ToList();

            var first = vertices.Count;
            Add(Vector3.zero);

            var spokes = new Vector3[SPOKES];
            for (var i = 0; i < SPOKES; i++)
            {
                var angle = i * Mathf.PI * 2f / SPOKES;
                spokes[i] = (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * (radius * Mathf.Lerp(0.4f, 1f, Next(random)));
            }

            // An inner and an outer ring, so the patch follows round surfaces.
            foreach (var spoke in spokes) Add(spoke * 0.55f);
            foreach (var spoke in spokes) Add(spoke);

            for (var i = 0; i < SPOKES; i++)
            {
                var inner = first + 1 + i;
                var nextInner = first + 1 + (i + 1) % SPOKES;
                indices.AddRange([first, inner, nextInner]);
                indices.AddRange([inner, inner + SPOKES, nextInner + SPOKES]);
                indices.AddRange([inner, nextInner + SPOKES, nextInner]);
            }

            continue;

            // Drops a point of the patch onto the surface. Where it would hang over an edge, pulls it towards the centre.
            void Add(Vector3 offset)
            {
                var point = center + normal * LIFT;
                for (var attempt = 0; attempt < 4; attempt++, offset *= 0.6f)
                {
                    if (!Project(near, center + offset, normal, out var hit)) continue;
                    point = hit;
                    break;
                }

                vertices.Add(point);
                uvs.Add(new Vector2(Vector3.Dot(point, side), Vector3.Dot(point, other)) * 4f + uvOffset);
            }
        }

        var mesh = new Mesh { name = "Rust" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();

        var decals = new GameObject("Rust");
        decals.transform.SetParent(signal, false);
        decals.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = decals.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = models.GetMaterial("Rust");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return decals;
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
