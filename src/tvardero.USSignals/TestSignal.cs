using System.Reflection;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>A manually placed three head mast and a two head dwarf near it, used to check how the models look in game.</summary>
internal sealed class TestSignal(ModelLibrary models, UnityModManager.ModEntry.ModLogger logger)
{
    private readonly GameGlare _glare = new(logger);
    private readonly Rust _mastRust = new(models, 18);
    private readonly Rust _dwarfRust = new(models, 7);

    private const float SEARCH_INTERVAL = 2f;
    private const float FLASH_HALF_PERIOD = 0.5f;

    private static readonly string[] Mounts = ["Mount_Top", "Mount_Middle", "Mount_Bottom"];

    private readonly List<SignalLamp[]> _lamps = [];
    private readonly List<SignalLamp[]> _dwarfLamps = [];
    private GameObject? _root;
    private GameObject? _dwarf;
    private Component? _curve;
    private MethodInfo? _getPointAt;
    private string? _trackName;
    private float _nextSearch;
    private bool _failed;

    public string Status { get; private set; } = "Waiting for the world to load.";

    public void Remove()
    {
        if (_root != null) Object.Destroy(_root);
        if (_dwarf != null) Object.Destroy(_dwarf);
        _root = null;
        _dwarf = null;
        _mastRust.Remove();
        _dwarfRust.Remove();
        _lamps.Clear();
        _dwarfLamps.Clear();
        _failed = false;
    }

    public void Update(Settings settings)
    {
        if (!settings.ShowSignal)
        {
            Remove();
            Status = "Hidden.";
            return;
        }

        if (_trackName != settings.TrackName)
        {
            Remove();
            _curve = null;
            _trackName = settings.TrackName;
            _nextSearch = 0f;
        }

        // Unity reports destroyed objects as null, which covers leaving to the main menu.
        if (_curve == null && !FindTrack()) return;
        if (_failed) return;

        try
        {
            if (_root == null) Build();
            Place(settings);
            Light(settings);
        }
        catch (Exception e)
        {
            Remove();
            _failed = true;
            Status = "Failed to create the signal, see the Unity Mod Manager log.";
            logger.LogException("Test signal", e);
        }
    }

    private bool FindTrack()
    {
        if (Time.unscaledTime < _nextSearch) return false;
        _nextSearch = Time.unscaledTime + SEARCH_INTERVAL;

        var track = GameObject.Find(_trackName);
        if (track == null)
        {
            Status = $"Track {_trackName} not found. Load a save first.";
            return false;
        }

        // Read the curve by reflection, so that compiling needs no game assemblies.
        var curve = track.GetComponent("BezierCurve");
        _getPointAt = curve == null ? null : curve.GetType().GetMethod("GetPointAt", [typeof(float)]);
        if (_getPointAt == null)
        {
            Status = $"Track {_trackName} has no readable curve.";
            return false;
        }

        _curve = curve;
        _failed = false;
        logger.Log($"Found track {_trackName}");
        return true;
    }

    private Vector3 PointAt(float t) => (Vector3)_getPointAt!.Invoke(_curve, [Mathf.Clamp01(t)]);

    private void Build()
    {
        _root = new GameObject("US Signals test signal");
        _root.transform.SetParent(_curve!.transform, false); // moves with the world origin shift
        BuildDwarf();

        var mounts = models.Spawn("Mast_3Head", _root.transform).Mounts;
        _lamps.Clear();

        foreach (var mount in Mounts)
        {
            var head = models.Spawn("Head_3Light", _root.transform);
            head.Root.transform.localPosition = mounts[mount];
            _lamps.Add(
            [
                new SignalLamp(head.Renderers["Lens_1"], Lamp.Green, _glare),
                new SignalLamp(head.Renderers["Lens_2"], Lamp.Yellow, _glare),
                new SignalLamp(head.Renderers["Lens_3"], Lamp.Red, _glare),
            ]);
        }
    }

    private void BuildDwarf()
    {
        _dwarf = new GameObject("US Signals test dwarf");
        _dwarf.transform.SetParent(_curve!.transform, false);

        var lenses = models.Spawn("Dwarf2_GYR_GYR", _dwarf.transform).Renderers;
        _dwarfLamps.Clear();

        foreach (var head in new[] { "Top", "Bottom" })
        {
            _dwarfLamps.Add(
            [
                new SignalLamp(lenses[$"Lens_{head}_Green"], Lamp.Green, _glare),
                new SignalLamp(lenses[$"Lens_{head}_Yellow"], Lamp.Yellow, _glare),
                new SignalLamp(lenses[$"Lens_{head}_Red"], Lamp.Red, _glare),
            ]);
        }
    }

    private void Place(Settings settings)
    {
        var firstEnd = PointAt(0f);
        var lastEnd = PointAt(1f);
        var westIsFirst = firstEnd.x <= lastEnd.x;

        // Chord length of short steps is close enough to the arc length for a hand placed signal.
        var length = 0f;
        var previous = firstEnd;
        for (var i = 1; i <= 64; i++)
        {
            var next = PointAt(i / 64f);
            length += Vector3.Distance(previous, next);
            previous = next;
        }

        var position = PlaceBeside(_root!, settings.DistanceFromWestEnd, settings.MastRightOffset);
        _mastRust.Apply(_root!, SeedFor(_root!));

        // "Before" the mast is towards where the approaching train comes from.
        var dwarfDistance = settings.DistanceFromWestEnd + (settings.Westbound ? settings.DwarfAhead : -settings.DwarfAhead);
        _dwarf!.SetActive(settings.ShowDwarf);
        PlaceBeside(_dwarf, dwarfDistance, settings.DwarfRightOffset);
        _dwarfRust.Apply(_dwarf, SeedFor(_dwarf));

        var camera = Camera.main;
        Status = camera == null
            ? "Signal placed."
            : $"Signal placed, {Vector3.Distance(camera.transform.position, position):0} m from you.";
        return;

        Vector3 PlaceBeside(GameObject signal, float distanceFromWestEnd, float rightOffset)
        {
            var fraction = Mathf.Clamp01(distanceFromWestEnd / Mathf.Max(length, 1f));
            var t = westIsFirst ? fraction : 1f - fraction;

            var eastward = PointAt(t + 0.005f) - PointAt(t - 0.005f);
            if (!westIsFirst) eastward = -eastward;
            eastward.y = 0f;

            var travel = (settings.Westbound ? -eastward : eastward).normalized;
            var right = Vector3.Cross(Vector3.up, travel);
            var point = PointAt(t) + right * rightOffset + Vector3.up * settings.HeightAdjust;

            // The lit face (+Z) looks at the approaching train.
            signal.transform.SetPositionAndRotation(point, Quaternion.LookRotation(-travel, Vector3.up));
            return point;
        }
    }

    /// <summary>The same place in the world gives the same rust. Relative to the track, so the origin shift has no effect.</summary>
    private int SeedFor(GameObject signal)
    {
        var local = _curve!.transform.InverseTransformPoint(signal.transform.position);
        unchecked
        {
            var seed = (int)2166136261;
            foreach (var c in _trackName!) seed = (seed ^ c) * 16777619;
            foreach (var v in new[] { local.x, local.y, local.z }) seed = (seed ^ Mathf.RoundToInt(v * 2f)) * 16777619;
            return seed;
        }
    }

    private void Light(Settings settings)
    {
        Light(_lamps, settings.Aspect.Heads(), settings);
        // The dwarf's top and bottom heads show what the mast's middle and bottom heads would.
        Light(_dwarfLamps, settings.DwarfAspect.Heads().Skip(1).ToArray(), settings);
    }

    private static void Light(List<SignalLamp[]> lamps, HeadState[] heads, Settings settings)
    {
        var flashOn = Time.unscaledTime % (FLASH_HALF_PERIOD * 2f) < FLASH_HALF_PERIOD;
        var camera = Camera.main;
        Vector3? eye = camera == null ? null : camera.transform.position;

        for (var head = 0; head < lamps.Count; head++)
        for (var lamp = 0; lamp < lamps[head].Length; lamp++)
        {
            var on = heads[head].Lamp == (Lamp)lamp && (!heads[head].Flashing || flashOn);
            lamps[head][lamp].Set(on, settings, eye);
        }
    }
}
