using tvardero.USSignals.Placement;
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

    /// <summary>A signal with one head, which is then also its bottom head.</summary>
    private bool _singleHead;

    private RouteReach _reach;

    private Rulebook _rulebook = null!;

    /// <summary>A dwarf without the top head, which would only ever show red. Its one head is the bottom one.</summary>
    private bool _lowerOnly;

    /// <summary>The restricting aspect this signal is built for. Not always the selected one.</summary>
    public RestrictingAspect Restricting { get; private set; }

    /// <summary>How many heads this signal is built with.</summary>
    public int Heads { get; private set; }

    protected HeadState Top = new(HeadColour.Red);
    protected HeadState Bottom = new(HeadColour.Red);
    protected Indication Indication = Indication.Stop;

    protected static bool FlashOn => Time.unscaledTime % (FLASH_HALF_PERIOD * 2f) < FLASH_HALF_PERIOD;

    /// <param name="reach">The routes the signal can ever have. It is built without what it then never shows.</param>
    public static SignalStyle Create(HeadStyle style, Rulebook rulebook, RestrictingAspect restricting, bool dwarf, RouteReach reach,
                                     ModelLibrary models, GameGlare glare, Transform root)
    {
        // B&O has its own lunar pair, so restricting is always that, whatever the option says.
        if (style == HeadStyle.ColourPosition) restricting = RestrictingAspect.Lunar;

        // The second head is there if the rulebook ever lights it, apart from restricting, which a one head signal shows on its one
        // head. A yellow restricting also needs a head of its own under the approach yellow.
        var lower = Lights(reach.PossibleOnes()
            .Where(i => i != Indication.Restricting)
            .Select(i => rulebook.Heads(i, restricting, false).Bottom.Colour));
        var yellow = rulebook.Heads(Indication.Restricting, restricting, false).Bottom.Colour == HeadColour.Yellow;
        var heads = lower || yellow ? 2 : 1;

        // Every colour that each head can ever show, in the letters the models are named by.
        var states = reach.PossibleOnes().Select(i => rulebook.Heads(i, restricting, heads == 1)).ToArray();
        var colours = new[] { Letters(states.Select(s => s.Top.Colour)), Letters(states.Select(s => s.Bottom.Colour)) };
        if (heads == 1) colours = [colours[0]];

        // A dwarf does not keep a top head that only ever shows red. A yellow restricting still needs both heads.
        var lowerOnly = dwarf && heads == 2 && !yellow && !Lights(states.Select(s => s.Top.Colour));
        if (lowerOnly)
        {
            heads = 1;
            colours = [colours[1]];
        }

        SignalStyle created = style switch
        {
            HeadStyle.Searchlight => new SearchlightStyle(dwarf, heads, models, glare, root),
            HeadStyle.ColourPosition => new ColourPositionStyle(dwarf, reach, models, glare, root),
            HeadStyle.Semaphore => new SemaphoreStyle(dwarf, colours.Select(SemaphoreSet).ToArray(), models, glare, root),
            _ => new MultiChamberStyle(dwarf, colours, models, glare, root),
        };
        created._singleHead = heads == 1 && !lowerOnly;
        created._lowerOnly = lowerOnly;
        created._reach = reach;
        created._rulebook = rulebook;
        created.Restricting = restricting;
        created.Heads = heads;
        return created;
    }

    /// <summary>
    /// Whether a head with these states is worth having: it is not if it only ever shows red, or is always off. One that is
    /// sometimes red and sometimes off is kept, or the red would be lost.
    /// </summary>
    private static bool Lights(IEnumerable<HeadColour> states)
    {
        var used = new HashSet<HeadColour>(states);
        return used.Count > 1 || used.Any(c => c is not (HeadColour.Red or HeadColour.Off));
    }

    /// <summary>Red, which every head has, and the other colours used, from the top of a head.</summary>
    private static string Letters(IEnumerable<HeadColour> used)
    {
        var set = new HashSet<HeadColour>(used) { HeadColour.Red };
        return string.Concat(new[] { HeadColour.Green, HeadColour.Yellow, HeadColour.Red, HeadColour.Lunar }
            .Where(set.Contains)
            .Select(Letter));
    }

    /// <summary>Semaphores come in a few sets of roundels only, so this is the first one with all the colours.</summary>
    private static string SemaphoreSet(string colours) =>
        new[] { "R", "YR", "GYR", "YRL", "GYRL" }.First(set => colours.All(c => set.IndexOf(c) >= 0));

    protected static char Letter(HeadColour colour) => colour switch
    {
        HeadColour.Green => 'G',
        HeadColour.Yellow => 'Y',
        HeadColour.Lunar => 'L',
        _ => 'R',
    };

    protected static HeadColour Colour(char letter) => letter switch
    {
        'G' => HeadColour.Green,
        'Y' => HeadColour.Yellow,
        'L' => HeadColour.Lunar,
        _ => HeadColour.Red,
    };

    /// <summary>Which marker lamps tell the route: the suffix of B&O hover images.</summary>
    public virtual string Markers => "";

    /// <summary>What the heads of this signal show for an indication, from the top.</summary>
    public HeadState[] HeadsFor(Indication indication)
    {
        var (top, bottom) = States(_reach.Fit(indication));
        return Heads == 1 ? [top] : [top, bottom];
    }

    public virtual void Show(Indication indication)
    {
        Indication = _reach.Fit(indication);
        (Top, Bottom) = States(Indication);
    }

    /// <summary>The first and second head the signal is built with. A signal with one head only uses the first.</summary>
    private (HeadState Top, HeadState Bottom) States(Indication indication)
    {
        var (top, bottom) = _rulebook.Heads(indication, Restricting, _singleHead);
        return _lowerOnly ? (bottom, bottom) : (top, bottom);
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
    protected Vector3[] SpawnMast(int heads, string kind = "Mast")
    {
        var mast = Spawn($"{kind}_{heads}Head");
        return heads == 1 ? [mast.Mounts["Mount_Top"]] : [mast.Mounts["Mount_Top"], mast.Mounts["Mount_Bottom"]];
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
    /// <summary>The colouring the head models of one to four chambers come in. The lenses are named after it.</summary>
    private static readonly string[] ModelColours = ["R", "YR", "GYR", "GYRL"];

    private readonly List<(HeadColour[] Colours, SignalLamp[] Lamps)> _heads = [];

    /// <param name="dwarf">Whether this is a dwarf.</param>
    /// <param name="colours">The lenses of each head, from the top.</param>
    public MultiChamberStyle(bool dwarf, string[] colours, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn($"Dwarf{colours.Length}_" + string.Join("_", colours.Select(c => c.Length)));
            for (var i = 0; i < colours.Length; i++)
            {
                var head = i == 0 ? "Top" : "Bottom";
                var names = ModelColours[colours[i].Length - 1].Select(c => $"Lens_{head}_{Colour(c)}").ToArray();
                AddHead(model, names, colours[i]);
            }

            return;
        }

        var mounts = SpawnMast(colours.Length);
        for (var i = 0; i < mounts.Length; i++)
        {
            var names = Enumerable.Range(1, colours[i].Length).Select(n => $"Lens_{n}").ToArray();
            AddHead(Spawn($"Head_{colours[i].Length}Light", mounts[i]), names, colours[i]);
        }
    }

    /// <summary>Lenses and their colours are passed from the top.</summary>
    private void AddHead(SpawnedModel model, string[] lenses, string colours)
    {
        var lamps = new SignalLamp[lenses.Length];
        for (var i = 0; i < lamps.Length; i++)
        {
            var colour = Colour(colours[i]);
            var renderer = model.Renderer(lenses[i]);
            renderer.sharedMaterial = Models.GetMaterial($"SignalLens_{colour}");
            lamps[i] = SignalLamp.ForLens(renderer, LampColours.Of(colour), Glare);
        }

        _heads.Add((colours.Select(Colour).ToArray(), lamps));
        Lamps.AddRange(lamps);
    }

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var (colours, lamps) = _heads[i];
            var state = i == 0 ? Top : Bottom;
            var lit = !state.Flashing || FlashOn;
            for (var n = 0; n < lamps.Length; n++) lamps[n].Wanted = lit && colours[n] == state.Colour;
            Select(lamps);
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

    public SearchlightStyle(bool dwarf, int heads, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var model = Spawn($"Searchlight_Dwarf{heads}");
            for (var i = 1; i <= heads; i++) AddHead(model, $"Lens_{i}");
            return;
        }

        foreach (var mount in SpawnMast(heads)) AddHead(Spawn("Searchlight_Head", mount), "Lens_1");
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

            var off = state.Colour == HeadColour.Off;
            if (!off && state.Colour != head.Target)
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

            head.Lamp.On = !off && !head.Moving && (!state.Flashing || FlashOn);
        }

        base.Tick(deltaTime, settings, eye);
    }

    public override void Snap(Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var head = _heads[i];
            var colour = (i == 0 ? Top : Bottom).Colour;
            if (colour != HeadColour.Off) head.Target = colour;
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
    private readonly List<(char Pair, SignalLamp Lamp)> _main = [];
    private readonly SignalLamp[] _target;
    private SignalLamp? _markerTop;
    private SignalLamp? _markerBottom;

    public override float ExtraTrackDistance => 0.2f;

    public override string Markers => _markerBottom == null ? "1" : _markerTop == null ? "B" : "2";

    public ColourPositionStyle(bool dwarf, RouteReach reach, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        var straight = reach.Possible(Indication.Approach);
        var diverging = reach.Possible(Indication.DivergingApproach);
        // The green pair is covered where no route can ever be clear.
        var pairs = reach.Possible(Indication.Clear) || reach.Possible(Indication.DivergingClear) ? "GYRL" : "YRL";

        if (dwarf)
        {
            var model = Spawn($"CPL_Dwarf_{pairs}_{(straight ? "M" : "0")}_{(diverging ? "M" : "0")}");
            AddPairs(model, pairs);
            if (straight) _markerTop = Marker(model, "Lens_T2");
            if (diverging) _markerBottom = Marker(model, "Lens_B2");
            _target = _main.Select(m => m.Lamp).ToArray();
            return;
        }

        var mast = Spawn("CPL_Mast");
        AddPairs(Spawn($"CPL_Head_{pairs}", mast.Mounts["Mount_Top"]), pairs);
        _target = _main.Select(m => m.Lamp).ToArray();
        // Route signalling only ever lights the middle marker lamps, so the bars are built without the others.
        if (straight) _markerTop = Marker(Spawn("CPL_SpeedBar_M", mast.Mounts["Mount_Bar_Top"]), "Lens_2");
        if (diverging) _markerBottom = Marker(Spawn("CPL_SpeedBar_M", mast.Mounts["Mount_Bar_Bottom"]), "Lens_2");
    }

    private void AddPairs(SpawnedModel model, string pairs)
    {
        foreach (var pair in pairs)
        {
            var colour = LampColours.Of(Colour(pair));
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
            Indication.Clear or Indication.DivergingClear => 'G',
            Indication.Approach or Indication.DivergingApproach => 'Y',
            Indication.Restricting => 'L',
            _ => 'R',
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

    /// <param name="dwarf">Whether this is a dwarf.</param>
    /// <param name="colours">The roundels of each arm, from the top.</param>
    public SemaphoreStyle(bool dwarf, string[] colours, ModelLibrary models, GameGlare glare, Transform root) : base(models, glare, root)
    {
        if (dwarf)
        {
            var body = Spawn($"Semaphore_Dwarf{colours.Length}");
            for (var i = 0; i < colours.Length; i++)
            {
                var mount = colours.Length == 1 ? "Mount_Pivot" : i == 0 ? "Mount_Pivot_Top" : "Mount_Pivot_Bottom";
                var arm = Spawn($"Semaphore_DwarfArm_{colours[i]}", body.Mounts[mount]);
                AddArm(arm, Vector3.zero, body.Renderer($"Lens_{i + 1}"));
            }

            return;
        }

        var mounts = SpawnMast(colours.Length, "SemaphoreMast");
        for (var i = 0; i < mounts.Length; i++)
        {
            var head = Spawn($"Semaphore_Square_{colours[i]}", mounts[i]);
            AddArm(head, head.Mounts["Mount_Pivot"], head.Renderer("Lens_1"));
        }
    }

    private void AddArm(SpawnedModel model, Vector3 pivotPosition, MeshRenderer lens)
    {
        var pivot = new GameObject("Arm pivot").transform;
        pivot.SetParent(model.Root.transform, false);
        pivot.localPosition = pivotPosition;

        var parts = model.Parts.Where(p => p.Name == "Arm").ToArray();
        foreach (var p in parts)
        {
            p.Renderer.transform.SetParent(pivot, false);
            p.Renderer.transform.localPosition = -pivotPosition;
        }

        // The roundel covers the lamp, so the light and glare go in front of the roundel.
        var center = lens.GetComponent<MeshFilter>().sharedMesh.bounds.center + Vector3.forward * 0.06f;
        var lamp = new SignalLamp(lens.transform, null, center, LampColours.Red, Glare) { On = true };
        Lamps.Add(lamp);

        var glass = parts.Where(p => p.Material.StartsWith("SignalGlass_", StringComparison.Ordinal)).ToArray();
        var positions = Positions.Where(position => glass.Any(g => g.Material == position.Glass)).ToArray();
        _arms.Add(new Arm(pivot, lamp, glass, positions));
    }

    // An arm always shows something, so for a dark head it is level.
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
            arm.Lamp.On = state.Colour != HeadColour.Off && (!state.Flashing || FlashOn);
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
            var state = i == 0 ? Top : Bottom;
            arm.Angle = Target(state);
            arm.Speed = 0f;
            arm.Lamp.On = state.Colour != HeadColour.Off;
            arm.Lamp.Tick(10f, settings, eye);
            Pose(arm, settings, eye);
        }
    }

    private static void Pose(Arm arm, Settings settings, Vector3 eye)
    {
        // +Z looks at the driver, whose right is -X, so a rising arm turns clockwise around Z.
        arm.Pivot.localRotation = Quaternion.Euler(0f, 0f, -arm.Angle);

        // Only the roundels this arm has: it was built without those it never stops at.
        var position = arm.Positions[0];
        foreach (var other in arm.Positions)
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

    private sealed class Arm(Transform pivot, SignalLamp lamp, SpawnedPart[] glass, (float Angle, string Glass, Color Colour)[] positions)
    {
        public readonly (float Angle, string Glass, Color Colour)[] Positions = positions;
        public readonly Transform Pivot = pivot;
        public readonly SignalLamp Lamp = lamp;
        public readonly SpawnedPart[] Glass = glass;
        public readonly MaterialPropertyBlock Properties = new();
        public float Angle;
        public float Speed;
    }
}
