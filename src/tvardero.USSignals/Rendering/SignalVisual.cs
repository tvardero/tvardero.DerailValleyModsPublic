using System.Reflection;
using System.Text.RegularExpressions;
using Signals.Common;
using Signals.Common.Aspects;
using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Hud;
using tvardero.USSignals.Patches;
using tvardero.USSignals.Placement;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.Rendering;

/// <summary>Sits on every signal DV Signals places and draws it in the selected style.</summary>
internal sealed class SignalVisual : MonoBehaviour
{
    private const float ACTIVE_DISTANCE = 2000f;
    private const float RUST_DISTANCE = 80f;
    private const float SLEEP_INTERVAL = 0.5f;
    private const float PROBE_DISTANCE = 300f; // the game loads tunnels only around the player
    private const float PROBE_INTERVAL = 2f;

    // From the middle of the track to a signal on a tunnel wall, the same for every style. The widest unit reaches 31 cm
    // towards the track, and trains 1.75 m from its middle.
    private const float TUNNEL_DISTANCE = 2.15f;

    private static readonly HashSet<SignalVisual> Alive = [];
    private static Settings _settings = null!;
    private static ModelLibrary _models = null!;
    private static GameGlare _glare = null!;
    private static UnityModManager.ModEntry.ModLogger _logger = null!;
    private static Camera? _camera;
    private static int _cameraFrame;

    public bool Dwarf;
    public int Routes = 1;
    public bool Distant;

    /// <summary>The signal a distant announces.</summary>
    private SignalVisual? _home;

    /// <summary>One object per <see cref="Indication" />, which DV Signals switches on with its aspect.</summary>
    public GameObject[] Markers = [];

    /// <summary>Everything, until the placer says what this signal can have in front of it.</summary>
    private RouteReach _reach = RouteReach.All;

    private SignalStyle? _style;
    private HeadStyle _builtStyle;
    private Rulebook? _builtRulebook;
    private RouteReach _builtReach;
    private GameObject? _view;
    private Rust? _rust;
    private Indication _indication = Indication.Stop;
    private float _wakeAt;
    private bool _snap = true;

    /// <summary>How far the wall of the tunnel is from the middle of the track, if the signal is in one.</summary>
    private float? _wall;

    /// <summary>What the number plate of an intermediate signal reads.</summary>
    private (string Origin, string Number)? _plate;

    private float _probeAt;
    private bool _probeLogged;

    /// <summary>
    /// Nothing is left out unless DV Signals tells diverging routes as we do, or it could ask for a lamp that is not there. A
    /// mast placed for one route has no diverging aspects, whoever placed it.
    /// </summary>
    private RouteReach Reach
    {
        get
        {
            if (Distant || (_reach & RouteReach.Intermediate) != 0) return _reach;

            var reach = DivergingRoutesPatch.Patched ? _reach : RouteReach.All & (_reach | ~RouteReach.Restricting);
            return Routes == 1 ? reach & (RouteReach.AnyStraight | RouteReach.Restricting | RouteReach.StraightToDiverging) : reach;
        }
    }

    /// <summary>The aspect shown, in words, such as "Approach Diverging".</summary>
    public string AspectName =>
        _style == null ? "" : Regex.Replace(_style.AspectName(_indication), "(?<=[a-z])(?=[A-Z])", " ");

    /// <summary>The models of the mod's folder, for everything drawn beside the track.</summary>
    public static ModelLibrary Models => _models;

    public static GameGlare Glare => _glare;

    private HeadStyle SelectedStyle =>
        Distant ? _settings.Shared.DistantStyle
        : (_reach & RouteReach.Intermediate) != 0 ? _settings.Shared.AbsStyle
        : Dwarf ? _settings.Shared.DwarfStyle
        : _settings.Shared.MastStyle;

    public static void Setup(Settings settings, ModelLibrary models, UnityModManager.ModEntry.ModLogger logger)
    {
        _settings = settings;
        _models = models;
        _glare = new GameGlare(logger);
        _logger = logger;
    }

    /// <summary>Redraws the signals whose look changed in the settings. They keep their aspect.</summary>
    /// <param name="all">Redraws the others too, as after the rulebook files were read again.</param>
    public static void RebuildAll(bool all = false)
    {
        SignalShowcase.Refresh();
        foreach (var visual in Alive.ToArray())
        {
            if (visual == null || (!all && visual._builtStyle == visual.SelectedStyle
                                        && visual._builtRulebook == Rulebooks.Get(_settings.Shared.Rulebook)
                                        && visual._builtReach == visual.Reach))
                continue;
            visual.Build();
            visual.RefreshHighlight();
            visual.RefreshHover();
        }
    }

    /// <summary>Rebuilds the signal without what it can never show. Call before DV Signals creates its controller.</summary>
    public void Limit(RouteReach reach)
    {
        if (reach == _reach) return;
        _reach = reach;
        Build();
    }

    /// <summary>Gives an intermediate signal its number plate. Call before <see cref="Limit" />, which builds it.</summary>
    public void Number(string origin, string number) => _plate = (origin, number);

    /// <summary>Makes this distant follow <paramref name="home" />.</summary>
    public void Announce(SignalVisual home, RouteReach reach)
    {
        _home = home;
        Limit(reach);
    }

    // Built at once, because DV Signals collects the renderers right after it creates the signal.
    private void Awake()
    {
        Alive.Add(this);
        if (Distant)
        {
            // Until DV Signals says more, a distant asks to expect a stop.
            _reach = RouteReach.AnyDistant;
            _indication = Indication.Approach;
        }

        Build();
    }

    private void OnDestroy()
    {
        Alive.Remove(this);
        _rust?.Remove();
    }

    private void Build()
    {
        try
        {
            _rust?.Remove();
            _rust = null;
            if (_view != null)
            {
                _view.SetActive(false);
                _view.transform.SetParent(null);
                Destroy(_view);
            }

            _view = new GameObject("Visual");
            _view.transform.SetParent(transform, false);
            _builtStyle = SelectedStyle;
            _builtRulebook = Rulebooks.Get(_settings.Shared.Rulebook);
            _builtReach = Reach;

            // A rulebook without a distant group has no distant signals. The object stays for DV Signals, unseen.
            var shown = !Distant || (_builtRulebook.HasDistant && _builtStyle switch
            {
                HeadStyle.ColourPosition => Rulebooks.ColourPosition(_builtRulebook).HasDistant,
                HeadStyle.PositionLight or HeadStyle.ColourPositionPrr => Rulebooks.PositionLight(_builtRulebook).HasDistant,
                _ => true,
            });
            if (Distant) GetComponent<BoxCollider>().enabled = shown;
            if (!shown)
            {
                _style = null;
                return;
            }

            _style = SignalStyle.Create(_builtStyle, _builtRulebook, Dwarf, _wall != null, _builtReach, _models, _glare,
                _view.transform);
            _style.Reserved = _style.Stuck && IsReserved();
            _style.Show(_indication);
            SetHoverImages(_style);
            // +X is towards the track.
            var extra = _style.Hung ? TUNNEL_DISTANCE - PackBuilder.TrackDistance : _style.ExtraTrackDistance;
            _view.transform.localPosition = Vector3.left * extra;
            if (_plate is var (origin, number)) _style.Number(origin, number);
            if (_wall is { } wall) MountOnWall(wall);
            AddLevelsOfDetail(_view, _style.Parts);
            _snap = true;
        }
        catch (Exception e)
        {
            _style = null;
            _logger.LogException("Signal model", e);
        }
    }

    private void MountOnWall(float wall)
    {
        var view = _view!.transform;
        // Where the wall was found to be, for a ray that misses.
        var usual = wall - TUNNEL_DISTANCE;

        // The rock is uneven, so every part of the bracket looks for its own piece of it, from out over the track.
        float Rock(Vector3 point)
        {
            const float OUT = 1.2f;
            var from = view.TransformPoint(point + Vector3.right * OUT);
            var hit = TunnelProbe.Distance(from, view.TransformDirection(Vector3.left), OUT + 4f);
            return Mathf.Clamp(hit - OUT ?? usual, 0.3f, 4f);
        }

        if (_style!.MountOnWall(Rock) is not { } height) return;

        // Where the player points to see what the signal shows.
        var box = GetComponent<BoxCollider>();
        box.center = new Vector3(box.center.x, height, box.center.z);
        box.size = new Vector3(box.size.x, height * 2f, box.size.z);
    }

    /// <summary>Tunnels are only there to be found once the player is near.</summary>
    private void Probe(float distance)
    {
        if (_wall != null || Dwarf || distance > PROBE_DISTANCE || Time.unscaledTime < _probeAt) return;
        _probeAt = Time.unscaledTime + PROBE_INTERVAL;

        var aside = Vector3.ProjectOnPlane(-transform.right, Vector3.up).normalized;
        var along = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        var track = transform.position - aside * PackBuilder.TrackDistance;
        var inside = TunnelProbe.Check(track, along, aside, out var wall, out var found);

        // Once for each signal with something above it, to tell what the game has there.
        if (found.Length > 0 && !_probeLogged)
        {
            _probeLogged = true;
            var name = GetComponent<HudLabel>()?.Text;
            _logger.Log($"Signal {name} {(inside ? "is" : "is not")} in a tunnel: {found}, wall at {wall:0.0} m.");
        }

        if (!inside) return;
        _wall = wall;
        Build();
        RefreshHighlight();
    }

    /// <summary>DV Signals reads the image of the current aspect when the player points at the signal.</summary>
    private void SetHoverImages(SignalStyle style)
    {
        // As on the models, a D plate tells a distant apart, and a number plate an intermediate signal.
        Sprite Image(Indication indication)
        {
            var image = style.HoverImage(indication);
            return Distant ? HudIcons.WithDistantPlate(image)
                : (_reach & RouteReach.Intermediate) != 0 ? HudIcons.WithNumberPlate(image)
                : image;
        }

        GetComponent<SignalDefinition>().OffStateHUDSprite = Image(Indication.Stop);

        foreach (var aspect in GetComponentsInChildren<AspectBaseDefinition>(true))
        {
            // Aspects that are only conditions of other aspects have no changer.
            if (aspect.Changer == null) continue;
            var indication = Array.IndexOf(Markers, aspect.Changer.EnableObjects[0]);
            if (indication >= 0) aspect.HUDSprite = Image((Indication)indication);
        }
    }

    internal static void AddLevelsOfDetail(GameObject view, IReadOnlyList<SpawnedPart> parts)
    {
        var group = view.AddComponent<LODGroup>();
        var heights = new[] { 0.06f, 0.015f, 0.003f };
        group.SetLODs(heights.Select((height, lod) => new LOD(height, parts.Where(p => p.Lod == lod || p.Lod < 0)
                                                                          .Select(p => (Renderer)p.Renderer)
                                                                          .ToArray()))
                             .ToArray());
        group.RecalculateBounds();
    }

    private void Update()
    {
        if (_style == null || Time.unscaledTime < _wakeAt) return;

        var told = _indication;
        for (var i = 0; i < Markers.Length; i++)
        {
            if (Markers[i] == null || !Markers[i].activeSelf) continue;
            told = (Indication)i;
            break;
        }

        // A signal that no model fits ignores its aspect, and so must its distant.
        if (Distant && _home != null && _home._style is { Stuck: true } home)
            told = home.Reserved && _home._reach.HasFlag(RouteReach.Restricting) ? Indication.ApproachRestricting : Indication.Approach;

        if (_indication != told)
        {
            _indication = told;
            _style.Show(_indication);
        }

        // A signal that no model fits follows its reservation instead of its aspect.
        if (_style.Stuck && IsReserved() != _style.Reserved)
        {
            _style.Reserved = !_style.Reserved;
            _style.Show(_indication);
            SetHoverImages(_style);
            RefreshHover();
        }

        // Camera.main searches the scene, so ask once per frame for all signals.
        if (_cameraFrame != Time.frameCount)
        {
            _cameraFrame = Time.frameCount;
            _camera = Camera.main;
        }

        var camera = _camera;
        if (camera == null) return;

        var eye = camera.transform.position;
        var distance = Vector3.Distance(eye, transform.position);
        Probe(distance);
        if (_style == null) return;
        if (distance > ACTIVE_DISTANCE)
        {
            // Put out of sight signals in order once, then leave them alone for a while.
            _style.Snap(_settings, eye);
            _wakeAt = Time.unscaledTime + SLEEP_INTERVAL;
            _snap = true;
            return;
        }

        if (_snap) _style.Snap(_settings, eye);
        else _style.Tick(Time.deltaTime, _settings, eye);
        _snap = false;

        UpdateRust(distance);
    }

    /// <summary>
    /// DV Signals keeps showing the old image until the signal updates, which a distant only does when its home signal changes.
    /// </summary>
    private void RefreshHover()
    {
        var signal = GetSignal();
        signal?.GetType().GetMethod("UpdateHoverDisplay", Reflect.INSTANCE)?.Invoke(signal, null);
    }

    /// <summary>Whether the player has reserved the route through this signal.</summary>
    private bool IsReserved() => GetSignal() is { } signal && Reservations.Has(signal);

    /// <summary>The DV Signals object of this signal, once it has one.</summary>
    private object? GetSignal()
    {
        var link = GetComponent("SignalDefinitionToInstance");
        return link == null ? null : link.GetType().GetField("Signal", Reflect.INSTANCE)?.GetValue(link);
    }

    /// <summary>Rust patches take some work to lay out, and only show up close.</summary>
    private void UpdateRust(float distance)
    {
        if (distance > RUST_DISTANCE)
        {
            _rust?.Remove();
            _rust = null;
            return;
        }

        if (_rust != null) return;

        var controller = transform.parent;
        var track = controller.parent;
        var local = track == null ? controller.position : track.InverseTransformPoint(controller.position);
        unchecked
        {
            var seed = (int)2166136261;
            foreach (var v in new[] { local.x, local.y, local.z }) seed = (seed ^ Mathf.RoundToInt(v * 2f)) * 16777619;
            _rust = new Rust(_models, Dwarf ? 7 : 18);
            _rust.Apply(_view!, seed);
        }
    }

    /// <summary>The comms radio highlights the renderers DV Signals saw when it created the signal.</summary>
    private void RefreshHighlight()
    {
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        // The hover highlight keeps its own list, which would otherwise hold the destroyed renderers.
        var hover = GetComponent("SignalHover");
        if (hover != null)
        {
            Reflect.Find("Signals.Game.Util.ReflectionHelpers")
                   .GetMethod("SetRenderers", any | BindingFlags.Static)
                   ?.Invoke(null, [hover, GetComponentsInChildren<MeshRenderer>(true)]);
        }

        var signal = GetSignal();
        signal?.GetType()
              .GetProperty("HighlightRenderers", any)
              ?.SetValue(signal, GetComponentsInChildren<MeshRenderer>(true).Cast<Renderer>().ToArray());
    }
}
