using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>The models and lamps of one signal in one style, with the way it moves from one aspect to the next.</summary>
internal abstract class SignalStyle(ModelLibrary models, GameGlare glare, Transform root)
{
    private const float FLASH_HALF_PERIOD = 0.5f;

    protected readonly ModelLibrary Models = models;
    protected readonly GameGlare Glare = glare;
    protected readonly Transform Root = root;
    protected readonly List<SignalLamp> Lamps = [];

    /// <summary>Everything spawned, for the level of detail group.</summary>
    public readonly List<SpawnedPart> Parts = [];

    /// <summary>How much farther from the track than other styles this one stands, in metres.</summary>
    public virtual float ExtraTrackDistance => 0f;

    /// <summary>A mast with one head, which is then also its bottom head.</summary>
    private bool _singleHead;

    /// <summary>The restricting aspect this signal is built for. Not always the selected one.</summary>
    public RestrictingAspect Restricting { get; private set; }

    /// <summary>How many heads this signal is built with.</summary>
    public int Heads { get; private set; }

    protected HeadState Top = new(HeadColour.Red);
    protected HeadState Bottom = new(HeadColour.Red);
    protected Indication Indication = Indication.Stop;

    protected static bool FlashOn => Time.unscaledTime % (FLASH_HALF_PERIOD * 2f) < FLASH_HALF_PERIOD;

    public static SignalStyle Create(HeadStyle style, RestrictingAspect restricting, bool dwarf, int routes, ModelLibrary models,
                                     GameGlare glare, Transform root)
    {
        // B&O has its own lunar pair, so restricting is always that, whatever the option says.
        if (style == HeadStyle.ColourPosition) restricting = RestrictingAspect.Lunar;

        // Lunar lamps and roundels are only built in when restricting uses them.
        var lunar = restricting == RestrictingAspect.Lunar;

        // A yellow restricting needs a head of its own under the approach yellow, so a one-head mast gets a second one.
        var yellow = restricting is RestrictingAspect.Yellow or RestrictingAspect.FlashingYellow;
        if (!dwarf && routes == 1 && yellow) routes = 2;
        SignalStyle created = style switch
        {
            HeadStyle.Searchlight => new SearchlightStyle(dwarf, routes, models, glare, root),
            HeadStyle.ColourPosition => new ColourPositionStyle(dwarf, routes, models, glare, root),
            HeadStyle.Semaphore => new SemaphoreStyle(lunar, dwarf, routes, models, glare, root),
            _ => new MultiChamberStyle(lunar, dwarf, routes, models, glare, root),
        };
        created._singleHead = !dwarf && routes == 1 && !yellow;
        created.Restricting = restricting;
        created.Heads = dwarf ? 2 : routes;
        return created;
    }

    /// <summary>What the heads of this signal show for an indication, from the top.</summary>
    public HeadState[] HeadsFor(Indication indication)
    {
        var (top, bottom) = AspectTable.Heads(indication, Restricting, _singleHead);
        return Heads == 1 ? [top] : [top, bottom];
    }

    public virtual void Show(Indication indication)
    {
        Indication = indication;
        (Top, Bottom) = AspectTable.Heads(indication, Restricting, _singleHead);
    }

    public virtual void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        foreach (var lamp in Lamps) lamp.Tick(deltaTime, settings, eye);
    }

    /// <summary>Jumps to the shown aspect without any movement or fading.</summary>
    public virtual void Snap(Settings settings, Vector3 eye)
    {
        // The first pass puts the old lamps out, the second one lights the new ones.
        Tick(10f, settings, eye);
        Tick(10f, settings, eye);
    }

    protected SpawnedModel Spawn(string name, Vector3 position = default)
    {
        var model = Models.Spawn(name, Root, position);
        Parts.AddRange(model.Parts);
        return model;
    }

    /// <summary>Spawns a mast and returns the places for its heads, from the top.</summary>
    protected Vector3[] SpawnMast(int routes, string kind = "Mast")
    {
        var mast = Spawn($"{kind}_{routes}Head");
        return routes == 1 ? [mast.Mounts["Mount_Top"]] : [mast.Mounts["Mount_Top"], mast.Mounts["Mount_Bottom"]];
    }

    /// <summary>Lights the <see cref="SignalLamp.Wanted" /> lamps of a group, after the others have mostly gone dark.</summary>
    protected static void Select(SignalLamp[] group)
    {
        var clear = true;
        foreach (var lamp in group) clear &= lamp.Wanted || lamp.Level < 0.3f;
        foreach (var lamp in group) lamp.On = lamp.Wanted && clear;
    }
}

/// <summary>Heads with one lamp per colour.</summary>
internal sealed class MultiChamberStyle : SignalStyle
{
    private readonly List<SignalLamp[]> _heads = [];

    public MultiChamberStyle(bool lunar, bool dwarf, int routes, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn(lunar ? "Dwarf2_GYR_GYRL" : "Dwarf2_GYR_GYR");
            AddHead(model, "Lens_Top_Red", "Lens_Top_Yellow", "Lens_Top_Green");
            string[] bottom = ["Lens_Bottom_Red", "Lens_Bottom_Yellow", "Lens_Bottom_Green"];
            AddHead(model, lunar ? [..bottom, "Lens_Bottom_Lunar"] : bottom);
            return;
        }

        var mounts = SpawnMast(routes);
        for (var i = 0; i < mounts.Length; i++)
        {
            // Only the lowest head can show restricting.
            if (lunar && i == mounts.Length - 1) AddHead(Spawn("Head_4Light", mounts[i]), "Lens_3", "Lens_2", "Lens_1", "Lens_4");
            else AddHead(Spawn("Head_3Light", mounts[i]), "Lens_3", "Lens_2", "Lens_1");
        }
    }

    /// <summary>Lenses are passed in the order of <see cref="HeadColour" />.</summary>
    private void AddHead(SpawnedModel model, params string[] lenses)
    {
        var head = lenses.Select((lens, colour) => SignalLamp.ForLens(model.Renderer(lens), LampColours.Of((HeadColour)colour), Glare))
                         .ToArray();
        _heads.Add(head);
        Lamps.AddRange(head);
    }

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var head = _heads[i];
            var state = i == 0 ? Top : Bottom;
            var lit = !state.Flashing || FlashOn;
            for (var colour = 0; colour < head.Length; colour++) head[colour].Wanted = lit && colour == (int)state.Colour;
            Select(head);
        }

        base.Tick(deltaTime, settings, eye);
    }
}

/// <summary>
/// One lamp per head with a moving colour filter. The light goes out while the filter moves. Red is the filter's rest position in
/// the middle, so a change between green and yellow shows red on the way.
/// </summary>
internal sealed class SearchlightStyle : SignalStyle
{
    private const float FADE_TIME = 0.15f;
    private const float DARK_TIME = FADE_TIME + 0.1f;   // the colour changes once the light has faded and stayed out a moment
    private const float PASSING_TIME = 0.25f;

    private readonly List<Head> _heads = [];

    public SearchlightStyle(bool dwarf, int routes, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn("Searchlight_Dwarf2");
            AddHead(model, "Lens_1");
            AddHead(model, "Lens_2");
            return;
        }

        foreach (var mount in SpawnMast(routes)) AddHead(Spawn("Searchlight_Head", mount), "Lens_1");
    }

    private void AddHead(SpawnedModel model, string lens)
    {
        var lamp = SignalLamp.ForLens(model.Renderer(lens), LampColours.Red, Glare);
        // The filter slides over the lamp, fading it out and back in.
        lamp.RiseTime = FADE_TIME;
        lamp.FallTime = FADE_TIME;
        _heads.Add(new Head(lamp));
        Lamps.Add(lamp);
    }

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var head = _heads[i];
            var state = i == 0 ? Top : Bottom;

            if (state.Colour != head.Target)
            {
                head.Filter.Clear();
                if (head.Target != HeadColour.Red && state.Colour != HeadColour.Red) head.Filter.Enqueue(HeadColour.Red);
                head.Filter.Enqueue(state.Colour);
                head.Target = state.Colour;
                head.Moving = true;
                head.Time = 0f;
            }

            head.Time += deltaTime;
            if (head.Moving && head.Time >= DARK_TIME)
            {
                head.Lamp.Colour = LampColours.Of(head.Filter.Dequeue());
                head.Moving = false;
            }
            else if (!head.Moving && head.Filter.Count > 0 && head.Time >= DARK_TIME + PASSING_TIME)
            {
                head.Moving = true;
                head.Time = 0f;
            }

            head.Lamp.On = !head.Moving && (!state.Flashing || FlashOn);
        }

        base.Tick(deltaTime, settings, eye);
    }

    public override void Snap(Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var head = _heads[i];
            head.Target = (i == 0 ? Top : Bottom).Colour;
            head.Lamp.Colour = LampColours.Of(head.Target);
            head.Filter.Clear();
            head.Moving = false;
        }

        base.Snap(settings, eye);
    }

    private sealed class Head(SignalLamp lamp)
    {
        public readonly SignalLamp Lamp = lamp;
        public readonly Queue<HeadColour> Filter = new();
        public HeadColour Target = HeadColour.Red;
        public bool Moving;
        public float Time;
    }
}

/// <summary>
/// B&amp;O colour position light: a pair of lamps gives colour and angle, and a marker lamp above (straight) or below (diverging)
/// gives the route.
/// </summary>
internal sealed class ColourPositionStyle : SignalStyle
{
    private readonly List<(string Pair, SignalLamp Lamp)> _main = [];
    private readonly SignalLamp[] _target;
    private SignalLamp? _markerTop;
    private SignalLamp? _markerBottom;

    public override float ExtraTrackDistance => 0.2f;

    public ColourPositionStyle(bool dwarf, int routes, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn("CPL_Dwarf_GYRL_M_M");
            AddPairs(model, "G", "Y", "R", "L");
            _markerTop = Marker(model, "Lens_T2");
            _markerBottom = Marker(model, "Lens_B2");
            _target = _main.Select(m => m.Lamp).ToArray();
            return;
        }

        var mast = Spawn("CPL_Mast");
        AddPairs(Spawn("CPL_Head_GYRL", mast.Mounts["Mount_Top"]), "G", "Y", "R", "L");
        _target = _main.Select(m => m.Lamp).ToArray();
        // Route signalling only ever lights the middle marker lamps, so the bars are built without the others.
        _markerTop = Marker(Spawn("CPL_SpeedBar_M", mast.Mounts["Mount_Bar_Top"]), "Lens_2");
        if (routes == 2) _markerBottom = Marker(Spawn("CPL_SpeedBar_M", mast.Mounts["Mount_Bar_Bottom"]), "Lens_2");
    }

    private void AddPairs(SpawnedModel model, params string[] pairs)
    {
        foreach (var pair in pairs)
        {
            var colour = pair switch
            {
                "G" => LampColours.Green,
                "Y" => LampColours.Yellow,
                "R" => LampColours.Red,
                _ => LampColours.Lunar,
            };
            for (var i = 1; i <= 2; i++)
            {
                var lamp = SignalLamp.ForLens(model.Renderer($"Lens_{pair}{i}"), colour, Glare);
                _main.Add((pair, lamp));
                Lamps.Add(lamp);
            }
        }
    }

    private SignalLamp Marker(SpawnedModel model, string lens)
    {
        var lamp = SignalLamp.ForLens(model.Renderer(lens), LampColours.Lunar, Glare);
        Lamps.Add(lamp);
        return lamp;
    }

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        var pair = Indication switch
        {
            Indication.Clear or Indication.DivergingClear => "G",
            Indication.Approach or Indication.DivergingApproach => "Y",
            Indication.Restricting => "L",
            _ => "R",
        };

        foreach (var (name, lamp) in _main) lamp.Wanted = name == pair;
        Select(_target);

        if (_markerTop != null) _markerTop.On = Indication is Indication.Clear or Indication.Approach;
        if (_markerBottom != null) _markerBottom.On = Indication is Indication.DivergingClear or Indication.DivergingApproach;

        base.Tick(deltaTime, settings, eye);
    }
}

/// <summary>Upper quadrant semaphores. The arm turns, and the roundel that reaches the fixed lamp gives its colour at night.</summary>
internal sealed class SemaphoreStyle : SignalStyle
{
    private const string EMISSION_COLOR = "_EmissionColor";
    private const float SMOOTH_TIME = 0.53f;
    private const float MAX_SPEED = 56f; // degrees per second

    // Arm angle from horizontal, and the roundel that is at the lamp there.
    private static readonly (float Angle, string Glass, Color Colour)[] Positions =
    [
        (0f, "SignalGlass_Red", LampColours.Red),
        (45f, "SignalGlass_Yellow", LampColours.Yellow),
        (90f, "SignalGlass_Green", LampColours.Green),
        (-45f, "SignalGlass_Lunar", LampColours.Lunar),
    ];

    private readonly List<Arm> _arms = [];

    public SemaphoreStyle(bool lunar, bool dwarf, int routes, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn(lunar ? "Semaphore_Dwarf2_4Aspect" : "Semaphore_Dwarf2_3Aspect");
            AddArm(model, "Arm_Top", "Mount_Pivot_Top", "Lens_1");
            AddArm(model, "Arm_Bottom", "Mount_Pivot_Bottom", "Lens_2");
            return;
        }

        var mounts = SpawnMast(routes, "SemaphoreMast");
        for (var i = 0; i < mounts.Length; i++)
        {
            // Only the lowest arm can drop to restricting, so only it has the lunar roundel.
            var aspects = lunar && i == mounts.Length - 1 ? 4 : 3;
            AddArm(Spawn($"Semaphore_Square_{aspects}Aspect", mounts[i]), "Arm", "Mount_Pivot", "Lens_1");
        }
    }

    private void AddArm(SpawnedModel model, string part, string pivotMount, string lensName)
    {
        var pivot = new GameObject(part + " pivot").transform;
        pivot.SetParent(model.Root.transform, false);
        pivot.localPosition = model.Mounts[pivotMount];

        var parts = model.Parts.Where(p => p.Name == part).ToArray();
        foreach (var p in parts)
        {
            p.Renderer.transform.SetParent(pivot, false);
            p.Renderer.transform.localPosition = -pivot.localPosition;
        }

        // The roundel covers the lamp, so the light and glare go in front of the roundel.
        var lens = model.Renderer(lensName);
        var center = lens.GetComponent<MeshFilter>().sharedMesh.bounds.center + Vector3.forward * 0.06f;
        var lamp = new SignalLamp(lens.transform, null, center, LampColours.Red, Glare) { On = true };
        Lamps.Add(lamp);
        _arms.Add(new Arm(pivot, lamp, parts.Where(p => p.Material.StartsWith("SignalGlass_", StringComparison.Ordinal)).ToArray()));
    }

    // Without a lunar roundel, restricting is the arm position of its colour, with a flashing lamp where it flashes.
    private static float Target(HeadState state) => state.Colour switch
    {
        HeadColour.Lunar => -45f, // the arm drops
        HeadColour.Yellow => 45f,
        HeadColour.Green => 90f,
        _ => 0f,
    };

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _arms.Count; i++)
        {
            var arm = _arms[i];
            var state = i == 0 ? Top : Bottom;
            var target = Target(state);
            arm.Lamp.On = !state.Flashing || FlashOn;
            if (deltaTime > 0f)
                arm.Angle = Mathf.SmoothDamp(arm.Angle, target, ref arm.Speed, SMOOTH_TIME, MAX_SPEED, deltaTime);
            Pose(arm, settings, eye);
        }

        base.Tick(deltaTime, settings, eye);
    }

    public override void Snap(Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _arms.Count; i++)
        {
            var arm = _arms[i];
            arm.Angle = Target(i == 0 ? Top : Bottom);
            arm.Speed = 0f;
            arm.Lamp.On = true;
            arm.Lamp.Tick(10f, settings, eye);
            Pose(arm, settings, eye);
        }
    }

    private static void Pose(Arm arm, Settings settings, Vector3 eye)
    {
        // +Z looks at the driver, whose right is -X, so a rising arm turns clockwise around Z.
        arm.Pivot.localRotation = Quaternion.Euler(0f, 0f, -arm.Angle);

        var position = Positions[0];
        foreach (var other in Positions)
            if (Mathf.Abs(other.Angle - arm.Angle) < Mathf.Abs(position.Angle - arm.Angle))
                position = other;
        var covered = Mathf.Clamp01(1f - Mathf.Abs(position.Angle - arm.Angle) / 22.5f);
        arm.Lamp.Colour = position.Colour * covered;

        foreach (var glass in arm.Glass)
        {
            var glow = glass.Material == position.Glass
                ? position.Colour * (Tuning.LENS_BRIGHTNESS * covered * arm.Lamp.Level)
                : Color.black;
            arm.Properties.SetColor(EMISSION_COLOR, glow);
            glass.Renderer.SetPropertyBlock(arm.Properties);
        }
    }

    private sealed class Arm(Transform pivot, SignalLamp lamp, SpawnedPart[] glass)
    {
        public readonly Transform Pivot = pivot;
        public readonly SignalLamp Lamp = lamp;
        public readonly SpawnedPart[] Glass = glass;
        public readonly MaterialPropertyBlock Properties = new();
        public float Angle;
        public float Speed;
    }
}
