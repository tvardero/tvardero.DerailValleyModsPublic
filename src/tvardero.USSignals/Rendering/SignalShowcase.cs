using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Placement;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// A debug display by the Harbor station office: every model the mod can place, in the styles of the options, and every mast
/// again as it hangs in a tunnel. Each steps through its aspects. They are only pictures, which DV Signals knows nothing of.
/// </summary>
internal sealed class SignalShowcase : MonoBehaviour
{
    private const string STATION = "HB";
    private const float ASPECT_TIME = 5f;
    private const float RETRY_TIME = 2f;
    private const float BUILD_DISTANCE = 300f; // the game loads the ground only around the player
    private const float FURTHER = 30f; // on from the closest spot that fits, away from the office, where there is room

    private const float SPACING = 2.5f;
    private const float ROW_SPACING = 5f;
    private const float TRACK_CLEARANCE = 4f;
    private const float GROUND_TOLERANCE = 0.6f;
    private const float WALL_DISTANCE = 0.8f; // from the middle of a hung signal to its stand-in wall
    private const float LABEL_SCALE = 0.8f;

    private static SignalShowcase? _current;
    private static Material? _wallMaterial;
    private static float _retryAt;

    private readonly List<Exhibit> _exhibits = [];
    private Settings _settings = null!;
    private int _step;
    private float _startedAt;

    /// <summary>Why nothing is shown, or where it is. For the options.</summary>
    public static string Status { get; private set; } = "";

    private readonly record struct Variant(HeadStyle Style, SignalGroup Group, bool Dwarf, SignalType? Model, bool Tunnel)
    {
        public string Name =>
            (Tunnel ? "Tunnel " : "")
            + (Group switch { SignalGroup.Intermediate => "ABS ", SignalGroup.Distant => "Distant ", _ => "" })
            + (Model?.Key() ?? (Dwarf ? "dwarf" : "mast"));
    }

    private sealed class Exhibit(SignalStyle style, Indication[] aspects, GameObject view, string name)
    {
        public readonly SignalStyle Style = style;
        public readonly Indication[] Aspects = aspects;
        public readonly GameObject View = view;
        public readonly string Name = name;
        public GameObject? Label;
        public Rust? Rust;
    }

    /// <summary>Puts the display up or takes it down, following the options. Called every frame.</summary>
    public static void Sync(Settings settings)
    {
        if (!settings.Showcase)
        {
            Remove();
            return;
        }

        // The display goes with the world it was built in.
        if (_current != null || Time.unscaledTime < _retryAt) return;
        _retryAt = Time.unscaledTime + RETRY_TIME;

        try
        {
            Build(settings);
        }
        catch (Exception e)
        {
            Remove();
            Status = "Could not build the showcase, see the log.";
            Debug.LogException(e);
        }
    }

    /// <summary>Builds the display anew, after its looks changed in the options.</summary>
    public static void Refresh()
    {
        Remove();
        _retryAt = 0f;
    }

    public static void Remove()
    {
        if (_current != null) Destroy(_current.gameObject);
        _current = null;
        Status = "";
    }

    private static void Build(Settings settings)
    {
        var camera = Camera.main;
        if (camera == null || Office() is not { } office)
        {
            Status = "Showcase: load a save first.";
            return;
        }

        if (Vector3.Distance(camera.transform.position, office) > BUILD_DISTANCE)
        {
            Status = "Showcase: go to the Harbor station office.";
            return;
        }

        var variants = Variants(settings.Shared);
        var open = variants.Where(v => !v.Tunnel).ToList();
        var tunnel = variants.Where(v => v.Tunnel).ToList();
        var halfWidth = Math.Max(open.Count, tunnel.Count) * SPACING / 2f;

        var (tracks, carrier) = Tracks(office, 200f);
        if (carrier == null || Spot(office, halfWidth, tracks) is not var (position, rotation))
        {
            Status = "Showcase: no room found by the Harbor station office yet.";
            return;
        }

        var away = Vector3.ProjectOnPlane(position - office, Vector3.up).normalized;
        position += away * FURTHER;
        if (TunnelProbe.Distance(position + Vector3.up * 20f, Vector3.down, 40f) is { } drop) position.y += 20f - drop;

        var root = new GameObject("US signal showcase");
        root.transform.SetPositionAndRotation(position, rotation);
        // The track carries the display along when the game moves the world.
        root.transform.SetParent(carrier, true);
        _current = root.AddComponent<SignalShowcase>();
        _current._settings = settings;
        _current._startedAt = Time.unscaledTime;

        // The open line in front, and the tunnel's in the gaps behind.
        for (var i = 0; i < open.Count; i++)
            _current.TryAdd(open[i], new Vector3((i - (open.Count - 1) / 2f) * SPACING, 0f, 0f), i);
        for (var i = 0; i < tunnel.Count; i++)
            _current.TryAdd(tunnel[i], new Vector3((i - (tunnel.Count - 1) / 2f) * SPACING + SPACING / 2f, 0f, -ROW_SPACING), i + 100);

        Status = $"Showcase: {_current._exhibits.Count} signals, {Vector3.Distance(office, position):0} m from the Harbor station office.";
        Debug.Log($"[US Signals] {Status} Office at {office}, showcase at {position}.");
    }

    /// <summary>Every model of every group, in the style the options give that group, and the masts once more for tunnels.</summary>
    private static List<Variant> Variants(SharedSettings shared)
    {
        var rulebook = Rulebooks.Get(shared.Rulebook);
        var variants = new List<Variant>();

        Add(SignalGroup.ControlPoint, shared.MastStyle, false);
        Add(SignalGroup.ControlPoint, shared.DwarfStyle, true);
        Add(SignalGroup.Intermediate, shared.AbsStyle, false);
        Add(SignalGroup.Distant, shared.DistantStyle, false);
        // PRR has no tunnel signal of three heads.
        variants.AddRange(variants.Where(v => !v.Dwarf && !(v.Style is HeadStyle.PositionLight or HeadStyle.ColourPositionPrr
                                                            && v.Model == SignalType.Mast3))
                                  .Select(v => v with { Tunnel = true })
                                  .ToArray());
        return variants;

        void Add(SignalGroup group, HeadStyle style, bool dwarf)
        {
            // B&O signals have one model of each kind.
            if (style == HeadStyle.ColourPosition)
            {
                if (group != SignalGroup.Distant || (rulebook.HasDistant && Rulebooks.ColourPosition(rulebook).HasDistant))
                    variants.Add(new Variant(style, group, dwarf, null, false));
                return;
            }

            var book = SignalStyle.BookOf(style, group, rulebook);
            // A rulebook without a distant group has no distant signals.
            if (group == SignalGroup.Distant && !rulebook.HasDistant) return;
            variants.AddRange(book.Models(group)
                                  .Where(m => m.IsDwarf() == dwarf)
                                  .Select(m => new Variant(style, group, dwarf, m, false)));
        }
    }

    private static RouteReach ReachOf(SignalGroup group) => group switch
    {
        SignalGroup.Intermediate => RouteReach.Intermediate | RouteReach.FourState | RouteReach.HomeDiverging
                                    | RouteReach.AheadDiverging
                                    | RouteReach.StraightToRestricting | RouteReach.AheadRestricting,
        SignalGroup.Distant => RouteReach.AnyDistant,
        _ => RouteReach.All,
    };

    /// <summary>One model that cannot be built leaves the others on display.</summary>
    private void TryAdd(Variant variant, Vector3 place, int seed)
    {
        try
        {
            Add(variant, place, seed);
        }
        catch (Exception e)
        {
            Debug.LogError($"[US Signals] Showcase: {variant.Name} in {variant.Style} could not be built.");
            Debug.LogException(e);
        }
    }

    private void Add(Variant variant, Vector3 place, int seed)
    {
        var holder = new GameObject(variant.Name);
        holder.transform.SetParent(transform, false);
        var at = holder.transform.TransformPoint(place);
        if (TunnelProbe.Distance(at + Vector3.up * 2f, Vector3.down, 5f) is { } drop) place.y += 2f - drop;
        holder.transform.localPosition = place;

        var view = new GameObject("Visual");
        view.transform.SetParent(holder.transform, false);

        var rulebook = Rulebooks.Get(_settings.Shared.Rulebook);
        var reach = ReachOf(variant.Group);
        var style = SignalStyle.Create(variant.Style, rulebook, variant.Dwarf, variant.Tunnel, reach, SignalVisual.Models,
            SignalVisual.Glare, view.transform, variant.Model);
        if (variant.Group == SignalGroup.Intermediate) style.Number(STATION, "012");

        if (variant.Tunnel)
        {
            // A flat wall of our own stands in for the rock.
            var height = style.MountOnWall(point => WALL_DISTANCE + point.x);
            if (height is { } middle) Wall(holder.transform, middle * 2f);
        }

        // Aspects that a model shows as another one are stepped over.
        var aspects = reach.PossibleOnes()
                           .Where(i => variant.Model is not { } model
                                       || SignalStyle.BookOf(variant.Style, variant.Group, rulebook).Has(model, i, variant.Group))
                           .GroupBy(style.AspectName)
                           .Select(g => g.First())
                           .ToArray();

        var exhibit = new Exhibit(style, aspects, view, variant.Name);
        SignalVisual.AddLevelsOfDetail(view, style.Parts);
        exhibit.Rust = new Rust(SignalVisual.Models, variant.Dwarf ? 7 : 18);
        exhibit.Rust.Apply(view, seed);
        _exhibits.Add(exhibit);

        Show(exhibit);
        style.Snap(_settings, Eye());
    }

    private static void Wall(Transform holder, float height)
    {
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(wall.GetComponent<Collider>());
        wall.transform.SetParent(holder, false);
        wall.transform.localPosition = new Vector3(-WALL_DISTANCE - 0.1f, height / 2f, 0f);
        wall.transform.localScale = new Vector3(0.2f, height, 1.2f);

        if (_wallMaterial == null)
        {
            _wallMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.22f, 0.21f, 0.2f) };
            _wallMaterial.SetFloat("_Glossiness", 0.05f);
        }

        wall.GetComponent<MeshRenderer>().sharedMaterial = _wallMaterial;
    }

    /// <summary>Shows the aspect of the current step, and writes it in front of the signal.</summary>
    private void Show(Exhibit exhibit)
    {
        var aspect = exhibit.Aspects[_step % exhibit.Aspects.Length];
        exhibit.Style.Show(aspect);

        if (exhibit.Label != null) Destroy(exhibit.Label);
        exhibit.Label = new GameObject("Label");
        exhibit.Label.transform.SetParent(exhibit.View.transform.parent, false);
        exhibit.Label.transform.localPosition = new Vector3(0f, 0.12f, 0.8f);
        exhibit.Label.transform.localScale = Vector3.one * LABEL_SCALE;
        // Consumed, as the parts are only made while they are gone through.
        _ = NumberPlate.Build(exhibit.Label.transform, Vector3.zero, exhibit.Name, exhibit.Style.AspectName(aspect),
            SignalVisual.Models).ToList();
    }

    private void Update()
    {
        var step = (int)((Time.unscaledTime - _startedAt) / ASPECT_TIME);
        if (step != _step)
        {
            _step = step;
            foreach (var exhibit in _exhibits) Show(exhibit);
        }

        var eye = Eye();
        foreach (var exhibit in _exhibits) exhibit.Style.Tick(Time.deltaTime, _settings, eye);
    }

    private void OnDestroy()
    {
        foreach (var exhibit in _exhibits) exhibit.Rust?.Remove();
    }

    private static Vector3 Eye()
    {
        var camera = Camera.main;
        return camera != null ? camera.transform.position : Vector3.zero;
    }

    /// <summary>Where the office of the station is: the table the job booklets appear on, which is inside it.</summary>
    private static Vector3? Office()
    {
        var type = Reflect.FindByName("StationController");
        if (type == null) return null;

        foreach (var found in FindObjectsOfType(type))
        {
            var station = (Component)found;
            if (station.Get("stationInfo")?.Get("YardID") as string != STATION) continue;

            try
            {
                if (station.Get("jobBookletSpawnSurface") is Component table && table != null) return table.transform.position;
            }
            catch (MissingMemberException)
            {
                // The controller's own place will do.
            }

            return station.transform.position;
        }

        return null;
    }

    /// <returns>Points along the tracks around a place, and the nearest track's transform.</returns>
    private static (List<Vector3> Points, Transform? Nearest) Tracks(Vector3 around, float reach)
    {
        var points = new List<Vector3>();
        Transform? nearest = null;
        var distance = float.MaxValue;

        foreach (var track in FindObjectsOfType(Reflect.Find("RailTrack")))
        {
            var curve = WorldTracks.Curve(track);
            for (var i = 0; i + 1 < curve.Count; i++)
            {
                Vector3 a = ToVector(curve[i].Position), b = ToVector(curve[i].Handle2);
                Vector3 c = ToVector(curve[i + 1].Handle1), d = ToVector(curve[i + 1].Position);
                var length = Vector3.Distance(a, b) + Vector3.Distance(b, c) + Vector3.Distance(c, d);
                if (Vector3.Distance(a, around) > reach + length) continue;

                var steps = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
                for (var s = 0; s <= steps; s++)
                {
                    var t = (float)s / steps;
                    var u = 1f - t;
                    var point = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
                    points.Add(point);

                    var away = Vector3.Distance(point, around);
                    if (away >= distance) continue;
                    distance = away;
                    nearest = ((Component)track).transform;
                }
            }
        }

        return (points, nearest);

        static Vector3 ToVector(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
    }

    /// <summary>
    /// The closest flat and empty ground by the office, clear of tracks, that the display fits on, facing the office.
    /// </summary>
    private static (Vector3, Quaternion)? Spot(Vector3 office, float halfWidth, List<Vector3> tracks)
    {
        const float front = 1.5f;
        var back = -ROW_SPACING - 1f;

        for (var radius = 10f; radius <= 120f; radius += 4f)
        for (var angle = 0; angle < 360; angle += 20)
        {
            var away = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            var rotation = Quaternion.LookRotation(-away);
            var centre = office + away * radius;
            if (TunnelProbe.Distance(centre + Vector3.up * 4f, Vector3.down, 12f) is not { } drop) continue;
            centre.y += 4f - drop;
            // Not on a roof, nor far below the office.
            if (Mathf.Abs(centre.y - office.y) > 2.5f) continue;

            if (Clear(centre, rotation)) return (centre, rotation);
        }

        return null;

        bool Clear(Vector3 centre, Quaternion rotation)
        {
            var inverse = Quaternion.Inverse(rotation);
            foreach (var point in tracks)
            {
                var local = inverse * (point - centre);
                if (Mathf.Abs(local.x) < halfWidth + TRACK_CLEARANCE && local.z < front + TRACK_CLEARANCE && local.z > back - TRACK_CLEARANCE)
                    return false;
            }

            for (var x = -halfWidth; x <= halfWidth; x += 2f)
            for (var z = back; z <= front; z += 2f)
            {
                var above = centre + rotation * new Vector3(x, 3f, z);
                if (TunnelProbe.Distance(above, Vector3.down, 6f) is not { } drop || Mathf.Abs(drop - 3f) > GROUND_TOLERANCE)
                    return false;
            }

            // Nothing standing on it, from above the ground's bumps to above the masts.
            var size = new Vector3(halfWidth, 3f, (front - back) / 2f);
            var middle = centre + rotation * new Vector3(0f, 3.7f, (front + back) / 2f);
            return !Physics.CheckBox(middle, size, rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }
    }
}
