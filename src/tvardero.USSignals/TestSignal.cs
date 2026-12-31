using System.Reflection;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>One manually placed three head mast signal, used to check how the models look in game.</summary>
internal sealed class TestSignal(ModelLibrary models, UnityModManager.ModEntry.ModLogger logger)
{
    private const float SEARCH_INTERVAL = 2f;
    private const float FLASH_HALF_PERIOD = 0.5f;

    private static readonly string[] Mounts = ["Mount_Top", "Mount_Middle", "Mount_Bottom"];

    private readonly List<SignalLamp[]> _lamps = [];
    private GameObject? _root;
    private Component? _curve;
    private MethodInfo? _getPointAt;
    private string? _trackName;
    private float _nextSearch;
    private bool _failed;

    public string Status { get; private set; } = "Waiting for the world to load.";

    public void Remove()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _lamps.Clear();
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

        var mounts = models.Spawn("Mast_3Head", _root.transform).Mounts;
        _lamps.Clear();

        foreach (var mount in Mounts)
        {
            var head = models.Spawn("Head_3Light", _root.transform);
            head.Root.transform.localPosition = mounts[mount];
            _lamps.Add(
            [
                new SignalLamp(head.Renderers["Lens_1"], Lamp.Green),
                new SignalLamp(head.Renderers["Lens_2"], Lamp.Yellow),
                new SignalLamp(head.Renderers["Lens_3"], Lamp.Red),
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

        var fraction = Mathf.Clamp01(settings.DistanceFromWestEnd / Mathf.Max(length, 1f));
        var t = westIsFirst ? fraction : 1f - fraction;

        var eastward = PointAt(t + 0.005f) - PointAt(t - 0.005f);
        if (!westIsFirst) eastward = -eastward;
        eastward.y = 0f;

        var travel = (settings.Westbound ? -eastward : eastward).normalized;
        var right = Vector3.Cross(Vector3.up, travel);
        var position = PointAt(t) + right * settings.RightOffset + Vector3.up * settings.HeightOffset;

        // The lit face (+Z) looks at the approaching train.
        _root!.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-travel, Vector3.up));

        var camera = Camera.main;
        Status = camera == null
            ? "Signal placed."
            : $"Signal placed, {Vector3.Distance(camera.transform.position, position):0} m from you.";
    }

    private void Light(Settings settings)
    {
        var flashOn = Time.unscaledTime % (FLASH_HALF_PERIOD * 2f) < FLASH_HALF_PERIOD;
        var heads = settings.Aspect.Heads();

        for (var head = 0; head < _lamps.Count; head++)
        for (var lamp = 0; lamp < _lamps[head].Length; lamp++)
        {
            var on = heads[head].Lamp == (Lamp)lamp && (!heads[head].Flashing || flashOn);
            _lamps[head][lamp].Set(on, settings);
        }
    }
}
