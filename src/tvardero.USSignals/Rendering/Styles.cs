using tvardero.USSignals.Hud;
using tvardero.USSignals.Placement;
using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>The models and lamps of one signal in one style, with the way it moves from one aspect to the next.</summary>
internal abstract class SignalStyle(ModelLibrary models, GameGlare glare, Transform root)
{
    private const float FLASH_HALF_PERIOD = 0.5f;

    // How much tools/models/build.py has raised every mast. Number plates and tunnel signals did not go up with them.
    private const float MAST_RAISE = 0.3f;

    protected readonly ModelLibrary Models = models;
    protected readonly GameGlare Glare = glare;
    protected readonly Transform Root = root;
    protected readonly List<SignalLamp> Lamps = [];

    /// <summary>Everything spawned, for the level of detail group.</summary>
    public readonly List<SpawnedPart> Parts = [];

    /// <summary>How much farther from the track than other styles this one stands, in metres.</summary>
    public virtual float ExtraTrackDistance => 0f;

    /// <summary>Where a plate below the lowest head goes on the mast, if there is a mast.</summary>
    protected Vector3? MarkerMount;

    /// <summary>Whether this is a mast hung on a tunnel wall, built of dwarf units.</summary>
    private bool _hung;

    /// <summary>Whether it hangs on a tunnel wall rather than stands beside the track.</summary>
    public bool Hung => _hung;

    /// <summary>The box around a hung signal's units.</summary>
    private Bounds _extent;

    /// <summary>Where the back of their black cases is.</summary>
    private float _back;

    /// <summary>The heights at which the bracket straps a hung signal. Without any it picks its own.</summary>
    protected float[] Straps = [];

    /// <summary>Which set of the rulebook the signal follows.</summary>
    private SignalType _type;

    /// <summary>The topmost head of the model that is built.</summary>
    private int _first;

    private RouteReach _reach;

    private Rulebook _rulebook = null!;

    private bool _canRestrict;

    /// <summary>Whether no model of the rulebook fits, so that the signal ignores its aspect and stays at stop.</summary>
    public bool Stuck { get; private set; }

    /// <summary>Whether the route through a stuck signal is reserved, which lets it show restricting.</summary>
    public bool Reserved { get; set; }

    /// <summary>What went wrong while building signals, for the options.</summary>
    public static readonly HashSet<string> Errors = [];

    private HeadStyle _headStyle;
    private bool _dwarf;

    protected bool Dwarf => _dwarf;

    /// <summary>How many heads this signal is built with.</summary>
    public int Heads { get; private set; }

    private HeadState[] _shown = [new(HeadColour.Red)];
    protected Indication Indication = Indication.Stop;

    protected static bool FlashOn => Time.unscaledTime % (FLASH_HALF_PERIOD * 2f) < FLASH_HALF_PERIOD;

    /// <param name="onWall">Whether a mast hangs on a tunnel wall, which takes dwarf units. It shows what a mast shows.</param>
    /// <param name="reach">The routes the signal can ever have. It is built without what it then never shows.</param>
    /// <param name="model">The rulebook's model to build, in place of the one that fits the reach. B&amp;O has no such models.</param>
    public static SignalStyle Create(HeadStyle style, Rulebook rulebook, bool dwarf, bool onWall, RouteReach reach, ModelLibrary models,
                                     GameGlare glare, Transform root, SignalType? model = null)
    {
        var hung = onWall && !dwarf;
        // B&O signals have their own aspects, and always the one head.
        if (style == HeadStyle.ColourPosition)
        {
            var position = new ColourPositionStyle(dwarf, hung, reach, Rulebooks.ColourPosition(rulebook), models, glare, root)
            {
                _headStyle = style, _dwarf = dwarf, _reach = reach, Heads = 1,
            };
            if (hung) position.Hang();
            position.MarkDistant();
            return position;
        }

        // PRR signals have their own aspects too, written as a rulebook.
        var group = GroupOf(reach);
        rulebook = BookOf(style, group, rulebook);

        // The rulebook picks the model from what a signal here can show. Each of its heads gets a chamber for everything it can
        // then show.
        var possible = reach.PossibleOnes().ToArray();
        var distant = reach.HasFlag(RouteReach.Distant);
        if (model is { } forced) possible = possible.Where(i => rulebook.Has(forced, i, group)).ToArray();
        var choice = model is { } asked ? new ModelChoice(asked) : group switch
        {
            SignalGroup.Distant => rulebook.ChooseDistant(possible),
            SignalGroup.Intermediate => rulebook.ChooseIntermediate(possible),
            _ => rulebook.Choose(dwarf, possible),
        };
        var type = choice.Type;
        var stuck = choice.Unfit != null;
        if (stuck)
        {
            var error = $"Rulebook \"{rulebook.Name}\" has no {(distant ? "distant " : "")}{(dwarf ? "dwarf" : "mast")} for the aspect set "
                        + $"{string.Join(", ", choice.Unfit!)}. Such signals stay at {(distant ? "approach" : "stop")}"
                        + (choice.CanRestrict ? ", or show restricting while reserved." : ".");
            if (Errors.Add(error)) Debug.LogError($"[US Signals] {error}");
            possible = distant ? [Indication.Approach]
                : choice.CanRestrict ? [Indication.Stop, Indication.Restricting]
                : [Indication.Stop];
        }

        var whole = possible.Select(i => rulebook.Show(type, i, group)).ToArray();
        var (first, heads) = Rulebook.KeptHeads(dwarf, whole);
        var states = whole.Select(s => Rulebook.Reduce(s, first, heads)).ToArray();
        var colours = Enumerable.Range(0, heads).Select(head => Letters(states.Select(s => s[head].Colour), distant)).ToArray();

        // PRR has no tunnel signal of three heads: such a signal stays on its mast.
        if (style is HeadStyle.PositionLight or HeadStyle.ColourPositionPrr && heads > 2) hung = false;

        SignalStyle created = style switch
        {
            HeadStyle.PositionLight or HeadStyle.ColourPositionPrr => new PositionLightStyle(dwarf, hung, style == HeadStyle.ColourPositionPrr,
                Enumerable.Range(0, heads).Select(head => states.Select(s => s[head].Colour).Where(c => c != HeadColour.Off)
                                                                    .Distinct().ToArray()).ToArray(),
                models, glare, root),
            HeadStyle.Searchlight => new SearchlightStyle(dwarf, hung, heads, models, glare, root),
            HeadStyle.Semaphore => new SemaphoreStyle(dwarf, hung, colours, models, glare, root),
            _ => new MultiChamberStyle(dwarf, hung, colours, models, glare, root),
        };
        created._headStyle = style;
        created._dwarf = dwarf;
        created._type = type;
        created._first = first;
        created.Stuck = stuck;
        created._canRestrict = choice.CanRestrict;
        created._reach = reach;
        created._rulebook = rulebook;
        created.Heads = heads;
        if (hung) created.Hang();
        created.MarkDistant();
        return created;
    }

    /// <summary>The rulebook that a signal of a style and group follows. PRR signals have their own.</summary>
    public static Rulebook BookOf(HeadStyle style, SignalGroup group, Rulebook rulebook)
    {
        if (style is HeadStyle.PositionLight or HeadStyle.ColourPositionPrr) rulebook = Rulebooks.PositionLight(rulebook);
        return group == SignalGroup.Intermediate ? Rulebooks.Intermediates(rulebook) : rulebook;
    }

    /// <summary>Which of a rulebook's groups a signal with this reach is in.</summary>
    protected static SignalGroup GroupOf(RouteReach reach) =>
        (reach & RouteReach.Distant) != 0 ? SignalGroup.Distant
        : (reach & RouteReach.Intermediate) != 0 ? SignalGroup.Intermediate
        : SignalGroup.ControlPoint;

    /// <summary>The number plate of an intermediate signal, below its head.</summary>
    public void Number(string origin, string number)
    {
        if (NumberMount is { } mount) Parts.AddRange(NumberPlate.Build(Root, mount, origin, number, Models).ToList());
    }

    /// <summary>Where the number plate goes.</summary>
    protected virtual Vector3? NumberMount => _hung || MarkerMount is not { } mount ? MarkerMount : mount + Vector3.down * MAST_RAISE;

    /// <summary>Whether a hung signal clamps to the post of its bracket, rather than stands on its shelf.</summary>
    protected virtual bool Clamped => false;

    protected bool IsDistant => _reach.HasFlag(RouteReach.Distant);

    /// <summary>A D plate tells a distant from a signal that a train has to stop at.</summary>
    private void MarkDistant()
    {
        if (!IsDistant) return;

        PaintDistant();
        if (MarkerMount is { } mount) Spawn("Marker_D", mount);
    }

    /// <summary>Repaints what a distant has in its own colour.</summary>
    protected virtual void PaintDistant()
    {
    }

    /// <summary>Measures the units of a hung signal, before anything is added to them.</summary>
    private void Hang()
    {
        _hung = true;
        var first = true;
        foreach (var part in Parts)
        {
            var mesh = part.Renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            var bounds = new Bounds(Root.InverseTransformPoint(part.Renderer.transform.TransformPoint(mesh.center)), mesh.size);
            if (first) _extent = bounds;
            else _extent.Encapsulate(bounds);
            first = false;
            if (part.Material == "SignalBlack") _back = Math.Min(_back, bounds.min.z);
        }

        // A distant's plate and a number plate hang below the bracket.
        MarkerMount = new Vector3(0f, _extent.min.y - WallBracket.PLATE_DROP, 0f);
    }

    /// <summary>
    /// Puts a hung signal on a bracket on the wall beside it, with its middle at half the height of a mast's heads. Other
    /// signals stay where they are.
    /// </summary>
    /// <param name="rock">How far the wall is from a point of the signal, sideways away from the track.</param>
    /// <returns>The height of the middle of the signal, or null if it does not hang.</returns>
    public float? MountOnWall(Func<Vector3, float> rock)
    {
        if (!_hung) return null;

        var height = (MastMiddle() - MAST_RAISE) / 2f;
        Root.localPosition += Vector3.up * (height - _extent.center.y);

        var group = GroupOf(_reach);
        Parts.AddRange(WallBracket.Build(Root, Models, _extent, _back, Straps, rock, group != SignalGroup.ControlPoint,
            group == SignalGroup.Intermediate, Clamped));
        return height;
    }

    /// <summary>The height of the middle of the heads on the mast the signal would otherwise stand on.</summary>
    private float MastMiddle()
    {
        var mast = _headStyle == HeadStyle.ColourPosition ? "CPL_Mast"
            : $"Mast_{Heads}Head"; // semaphores too: their own masts are taller, for the arms to clear cars
        var heights = Models.Mounts(mast)
                            .Where(m => m.Key is "Mount_Top" or "Mount_Middle" or "Mount_Bottom")
                            .Select(m => m.Value.y)
                            .ToArray();
        return (heights.Max() + heights.Min()) / 2f;
    }

    /// <summary>
    /// The colours a head has lamps for, from the top of a head. Every head has at least the red one, except on a distant, which
    /// never asks for a stop: its heads have only what the rulebook has them show.
    /// </summary>
    private static string Letters(IEnumerable<HeadColour> used, bool distant)
    {
        var set = new HashSet<HeadColour>(used);
        set.Remove(HeadColour.Off);
        // A head that only ever stays dark still needs a lamp to be built.
        if (!distant) set.Add(HeadColour.Red);
        else if (set.Count == 0) set.Add(HeadColour.Yellow);

        return string.Concat(new[] { HeadColour.Green, HeadColour.Yellow, HeadColour.Red, HeadColour.Lunar }
            .Where(set.Contains)
            .Select(Letter));
    }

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

    /// <summary>The picture of the signal showing the indication.</summary>
    public virtual Sprite HoverImage(Indication indication) => HudIcons.Get(_dwarf, HeadsFor(indication));

    /// <summary>What the heads of this signal show for an indication, from the top.</summary>
    public HeadState[] HeadsFor(Indication indication) =>
        Rulebook.Reduce(_rulebook.Show(_type, Given(indication), GroupOf(_reach)), _first, Heads);

    /// <summary>The rulebook's name of the aspect the signal shows for the indication.</summary>
    public virtual string AspectName(Indication indication) =>
        _rulebook.ShownName(_type, Given(indication), GroupOf(_reach));

    /// <summary>What the signal goes by when asked for the indication, which differs if no model fits it.</summary>
    private Indication Given(Indication indication) =>
        !Stuck ? Warned(_reach.Fit(indication))
        : _reach.HasFlag(RouteReach.Distant) ? Indication.Approach
        : Reserved && _canRestrict ? Indication.Restricting
        : Indication.Stop;

    /// <summary>
    /// Three state block signalling has no advance warnings, so a model without a row of its own for restricting ahead shows
    /// clear, not the advance approach it may list.
    /// </summary>
    private Indication Warned(Indication indication) =>
        indication == Indication.AdvanceApproachRestricting && GroupOf(_reach) == SignalGroup.Intermediate
        && !_reach.HasFlag(RouteReach.FourState) && !_rulebook.Has(_type, indication, SignalGroup.Intermediate)
            ? Indication.Clear
            : indication;

    /// <summary>The indication as this signal can show it.</summary>
    protected Indication Fitted(Indication indication) => _reach.Fit(indication);

    public virtual void Show(Indication indication)
    {
        Indication = _reach.Fit(indication);
        _shown = HeadsFor(Indication);
    }

    /// <summary>What a head of the signal shows, counted from the top.</summary>
    protected HeadState State(int head) => _shown[Math.Min(head, _shown.Length - 1)];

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

    /// <summary>Spawns a dwarf model or, for a hung signal, the copy of it that tunnel masts have.</summary>
    protected SpawnedModel SpawnDwarf(string name, bool hung, Vector3 position = default) =>
        Spawn(hung ? "Tunnel_" + name : name, position);

    /// <summary>Spawns a mast and returns the places for its heads, from the top.</summary>
    protected Vector3[] SpawnMast(int heads, string kind = "Mast")
    {
        var mast = Spawn($"{kind}_{heads}Head");
        MarkerMount = mast.Mounts["Mount_Marker"];
        string[] places = heads switch { 1 => ["Top"], 2 => ["Top", "Bottom"], _ => ["Top", "Middle", "Bottom"] };
        return places.Select(place => mast.Mounts["Mount_" + place]).ToArray();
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
    /// <param name="hung">Whether this is a mast hung on a wall.</param>
    /// <param name="colours">The lenses of each head, from the top.</param>
    public MultiChamberStyle(bool dwarf, bool hung, string[] colours, ModelLibrary models, GameGlare glare, Transform root)
        : base(models, glare, root)
    {
        if ((dwarf || hung) && colours.Length > 2)
        {
            StackDwarfUnits(colours, hung);
            return;
        }

        if (dwarf || hung)
        {
            var model = SpawnDwarf($"Dwarf{colours.Length}_" + string.Join("_", colours.Select(c => c.Length)), hung);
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

    // As tools/models/build.py makes the dwarf units.
    private const float UNIT_PITCH = 0.254f;
    public const float UNIT_GAP = 0.127f;
    private const float BASE_HEIGHT = 0.1016f; // the short pole of a dwarf on the ground

    /// <summary>
    /// A dwarf of three heads, put together from single units. On the ground it stands on a foundation, hung it has a stem below
    /// the lowest unit too.
    /// </summary>
    private void StackDwarfUnits(string[] colours, bool hung)
    {
        var heights = new float[colours.Length];
        var at = 0f;
        if (!hung)
        {
            Spawn("Base_Dwarf");
            at = BASE_HEIGHT;
        }

        for (var i = colours.Length - 1; i >= 0; i--)
        {
            var gap = hung || i < colours.Length - 1 ? UNIT_GAP : 0f;
            if (gap > 0f) SpawnDwarf("DwarfStem", hung, Vector3.up * at);
            var half = colours[i].Length * UNIT_PITCH / 2f;
            heights[i] = at + gap + half;
            at = heights[i] + half;
        }

        // From the top, as the heads are counted.
        for (var i = 0; i < colours.Length; i++)
        {
            var names = ModelColours[colours[i].Length - 1].Select(c => $"Lens_Top_{Colour(c)}").ToArray();
            AddHead(SpawnDwarf($"DwarfHead_{colours[i].Length}", hung, Vector3.up * heights[i]), names, colours[i]);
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
            var state = State(i);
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

    public SearchlightStyle(bool dwarf, bool hung, int heads, ModelLibrary models, GameGlare glare, Transform root)
        : base(models, glare, root)
    {
        if (dwarf || hung)
        {
            var model = SpawnDwarf($"Searchlight_Dwarf{heads}", hung);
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
            var state = State(i);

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
            var colour = State(i).Colour;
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
/// PRR position light: the two or three lamps lit across a head give the aspect by their angle. In position light form they are
/// all one colour. In colour position light form each angle has its own colour, without the centre lamp, which is then only
/// the dot.
/// </summary>
internal sealed class PositionLightStyle : SignalStyle
{
    // The heads of a mast hung on a wall are the mast's own, made small (tools/models/export.py), as far apart as dwarf units.
    private const float TUNNEL_SCALE = 0.6f;
    private const float TUNNEL_RADIUS = 0.5f * TUNNEL_SCALE;

    private readonly bool _isDwarf;

    private readonly bool _coloured;
    private readonly bool _hung;
    private readonly bool _dotBelow;

    private readonly List<(string Place, SignalLamp Lamp)[]> _heads = [];

    public override float ExtraTrackDistance => _isDwarf ? 0f : 0.2f;

    /// <param name="dwarf">Whether this is a dwarf.</param>
    /// <param name="hung">Whether this is a mast hung on a wall.</param>
    /// <param name="coloured">Whether this is the colour position light.</param>
    /// <param name="shown">What each head can show, from the top. Places that never light get no lamp.</param>
    public PositionLightStyle(bool dwarf, bool hung, bool coloured, HeadColour[][] shown, ModelLibrary models, GameGlare glare,
                              Transform root) : base(models, glare, root)
    {
        _isDwarf = dwarf;
        _coloured = coloured;
        _hung = hung;
        // A lower mast head that only ever shows the dot is no head, just the lamp.
        bool DotOnly(int head) =>
            head > 0 && shown[head].Contains(HeadColour.Dot) && shown[head].All(c => c is HeadColour.Dot or HeadColour.Red);
        _dotBelow = !dwarf && DotOnly(shown.Length - 1);

        SpawnedModel? body = dwarf ? Spawn($"PRR_Dwarf{shown.Length}") : null;
        var mounts = dwarf ? [] : hung ? StackHeads(shown.Length) : SpawnMast(shown.Length);

        for (var head = 0; head < shown.Length; head++)
        {
            var model = body ?? SpawnDwarf(head == 0 ? "PRR_Head_Top" : DotOnly(head) ? "PRR_Head_Dot" : "PRR_Head_Bottom", hung, mounts[head]);
            var prefix = !_isDwarf ? "Mount_" : head == 0 ? "Mount_Top_" : "Mount_Bottom_";
            var at = body == null ? mounts[head] : Vector3.zero;

            var used = shown[head].SelectMany(colour => Places(head, colour)).Distinct().ToArray();
            _heads.Add(used.Select(place => (place, AddLamp(at + model.Mounts[prefix + place], place))).ToArray());

            // A place that never lights has a metal cover, as on a B&O head.
            foreach (var mount in model.Mounts)
                if (mount.Key.StartsWith(prefix, StringComparison.Ordinal) && !used.Contains(mount.Key.Substring(prefix.Length)))
                    AddCover(at + mount.Value);
        }
    }

    /// <summary>The places of the small heads, from the top, on one post that stands on the bracket.</summary>
    private Vector3[] StackHeads(int heads)
    {
        var places = new Vector3[heads];
        var at = 0f;
        for (var i = heads - 1; i >= 0; i--)
        {
            places[i] = Vector3.up * (at + MultiChamberStyle.UNIT_GAP + TUNNEL_RADIUS);
            at = places[i].y + TUNNEL_RADIUS;
        }

        var post = Models.Spawn("Tunnel_DwarfStem", Root);
        post.Root.transform.localScale = new Vector3(1f, places[0].y / MultiChamberStyle.UNIT_GAP, 1f);
        Parts.AddRange(post.Parts);
        Straps = places.Select(p => p.y).ToArray();
        return places;
    }

    /// <summary>The lamps lit for a colour on a head, counted from the top.</summary>
    private string[] Places(int head, HeadColour colour)
    {
        // The dot is one lamp by itself: the centre one of a mast head, the lower right one of a dwarf.
        if (colour == HeadColour.Dot) return [_isDwarf ? "BR" : "C"];
        // A lower head does not show red: it stays dark.
        if (colour == HeadColour.Off || (colour == HeadColour.Red && head > 0)) return [];

        // A dwarf has a square of lamps, and each pair takes two of its corners.
        if (_isDwarf)
        {
            return colour switch
            {
                HeadColour.Green => ["BR", "UR"],
                HeadColour.Yellow => ["BL", "UR"],
                HeadColour.Lunar => ["UL", "BR"],
                _ => ["BL", "BR"],
            };
        }

        var letter = Letter(colour);
        string[] pair = [letter + "1", letter + "2"];
        return _coloured ? pair : [..pair, "C"];
    }

    /// <summary>
    /// Position light lamps are amber on masts and white on dwarfs. The only colour on a colour position light dwarf is the red of
    /// stop.
    /// </summary>
    private Color LampColour(HeadColour colour)
    {
        if (!_isDwarf) return _coloured ? LampColours.Of(colour) : LampColours.Yellow;
        return _coloured && colour == HeadColour.Red ? LampColours.Red : LampColours.Lunar;
    }

    private void AddCover(Vector3 position) =>
        Spawn(_isDwarf ? "PRR_Cover_Dwarf" : _hung ? "Tunnel_PRR_Cover_Dwarf" : "PRR_Cover_Mast", position);

    private SignalLamp AddLamp(Vector3 position, string place)
    {
        var model = _isDwarf ? Spawn("PRR_Lamp_Dwarf", position)
            : Spawn(_hung ? "Tunnel_PRR_Lamp_Dwarf" : "PRR_Lamp_Mast", position);
        var renderer = model.Renderer("Lens_1");
        // An unlit lens of a mast has the tint of the one colour it shows. The others look dark.
        var tint = _isDwarf ? HeadColour.Lunar
            : !_coloured ? HeadColour.Yellow
            : place[0] switch { 'G' => HeadColour.Green, 'Y' => HeadColour.Yellow, 'R' => HeadColour.Red, _ => HeadColour.Lunar };
        renderer.sharedMaterial = Models.GetMaterial($"SignalLens_{tint}");

        var lamp = SignalLamp.ForLens(renderer, LampColour(tint), Glare);
        Lamps.Add(lamp);
        return lamp;
    }

    public override Sprite HoverImage(Indication indication) => HudIcons.PositionLight(_isDwarf, _coloured, _dotBelow, HeadsFor(indication));

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        for (var i = 0; i < _heads.Count; i++)
        {
            var state = State(i);
            var places = !state.Flashing || FlashOn ? Places(i, state.Colour) : [];
            var colour = LampColour(state.Colour);
            var clear = true;

            foreach (var (place, lamp) in _heads[i])
            {
                lamp.Wanted = places.Contains(place);
                // A dwarf lamp that changes between red and white goes dark first.
                if (lamp.Wanted && lamp.Colour != colour)
                {
                    if (lamp.Level < 0.3f) lamp.Colour = colour;
                    else lamp.Wanted = false;
                }

                clear &= places.Contains(place) || lamp.Level < 0.3f;
            }

            foreach (var (_, lamp) in _heads[i]) lamp.On = lamp.Wanted && clear;
        }

        base.Tick(deltaTime, settings, eye);
    }
}

/// <summary>
/// B&amp;O colour position light: a pair of lamps gives colour and angle, and marker lamps above and below it tell more, as
/// the B&amp;O rulebook has it.
/// </summary>
internal sealed class ColourPositionStyle : SignalStyle
{
    // What the models come with. The smallest that has all a signal can light is used.
    private static readonly string[] Pairs = ["G", "Y", "L", "GY", "GL", "YL", "YR", "GYL", "GYR", "YRL", "GYRL"];
    private static readonly string[] Bars = ["M", "LM", "MR", "LMR"];

    // A distant on a tunnel wall is built of dwarf units, which without the red pair come in these only.
    private static readonly string[] HungDistantPairs = ["GY", "GYL"];

    private static readonly (string Top, string Bottom)[] DwarfMarkers =
    [
        ("", ""), ("M", ""), ("", "M"), ("M", "M"), ("LM", ""), ("", "LM"), ("LM", "M"), ("M", "LM"), ("LM", "LM"), ("LMR", "LMR"),
    ];

    private readonly bool _isDwarf;
    private readonly bool _hung;
    private readonly bool _isDistant;
    private readonly SignalGroup _group;
    private readonly CplRulebook _book;
    private readonly List<(char Pair, SignalLamp Lamp)> _main = [];
    private readonly List<(CplMarkers Marker, SignalLamp Lamp)> _markers = [];
    private readonly SignalLamp[] _target;

    /// <summary>The marker lamps above and below the head that the signal is built with.</summary>
    private readonly string _top;

    private readonly string _bottom;

    public override float ExtraTrackDistance => 0.2f;

    public ColourPositionStyle(bool dwarf, bool hung, RouteReach reach, CplRulebook book, ModelLibrary models, GameGlare glare,
                               Transform root) : base(models, glare, root)
    {
        _isDwarf = dwarf;
        _hung = hung;
        _isDistant = reach.HasFlag(RouteReach.Distant);
        _group = GroupOf(reach);
        _book = book;

        // Pairs and marker lamps that can never light are left out. Only a distant goes without the red pair.
        var aspects = reach.PossibleOnes().Select(i => book.Show(dwarf, i, _group)).ToArray();
        var colours = aspects.Select(a => a.Light).Where(l => l.Colour != HeadColour.Off).Select(l => Letter(l.Colour))
            .Concat(_isDistant ? [] : ['R'])
            .ToArray();
        var lit = aspects.Aggregate(CplMarkers.O, (all, a) => all | a.Markers);
        var pairs = (hung && _isDistant ? HungDistantPairs.Concat(Pairs) : Pairs).First(p => colours.All(p.Contains));
        var top = Positions(lit, 'T');
        var bottom = Positions(lit, 'B');

        if (dwarf || hung)
        {
            (_top, _bottom) = DwarfMarkers.First(m => top.All(m.Top.Contains) && bottom.All(m.Bottom.Contains));
            // A head without any marker lamps has no model of its own, so it keeps the middle one above.
            if (_top.Length + _bottom.Length == 0) _top = "M";
            var model = SpawnDwarf($"CPL_Dwarf_{pairs}_{(_top.Length > 0 ? _top : "0")}_{(_bottom.Length > 0 ? _bottom : "0")}", hung);
            AddPairs(model, pairs);
            foreach (var position in _top) AddMarker(model, 'T', position, 'T');
            foreach (var position in _bottom) AddMarker(model, 'B', position, 'B');
        }
        else
        {
            var mast = Spawn("CPL_Mast");
            // The mast's own marker mount is above the head, where the marker lamps are.
            MarkerMount = mast.Mounts["Mount_Bar_Bottom"] + Vector3.down * 0.45f;
            AddPairs(Spawn($"CPL_Head_{pairs}", mast.Mounts["Mount_Top"]), pairs);
            _top = top.Length > 0 ? Bars.First(b => top.All(b.Contains)) : "";
            _bottom = bottom.Length > 0 ? Bars.First(b => bottom.All(b.Contains)) : "";
            AddBar(mast, "Mount_Bar_Top", 'T', _top);
            AddBar(mast, "Mount_Bar_Bottom", 'B', _bottom);
        }

        _target = _main.Select(m => m.Lamp).ToArray();
    }

    /// <summary>Which of L, M and R are lit above (T) or below (B).</summary>
    private static string Positions(CplMarkers lit, char row) =>
        string.Concat("LMR".Where(position => (lit & Marker(row, position)) != 0));

    private static CplMarkers Marker(char row, char position) => (CplMarkers)Enum.Parse(typeof(CplMarkers), $"{row}{position}");

    private void AddBar(SpawnedModel mast, string mount, char row, string positions)
    {
        if (positions.Length == 0) return;

        var bar = Spawn($"CPL_SpeedBar_{positions}", mast.Mounts[mount]);
        foreach (var position in positions) AddMarker(bar, row, position, null);
    }

    /// <summary>The lenses are numbered from the left, and on dwarfs also named after their row.</summary>
    private void AddMarker(SpawnedModel model, char row, char position, char? prefix)
    {
        var renderer = model.Renderer($"Lens_{prefix}{"LMR".IndexOf(position) + 1}");
        var lamp = SignalLamp.ForLens(renderer, position == 'R' ? LampColours.Yellow : LampColours.Lunar, Glare);
        _markers.Add((Marker(row, position), lamp));
        Lamps.Add(lamp);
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

    // There are no heads of a rulebook model to look up.
    public override void Show(Indication indication) => Indication = Fitted(indication);

    public override string AspectName(Indication indication) => _book.ShownName(_isDwarf, Fitted(indication), _group);

    public override Sprite HoverImage(Indication indication) =>
        HudIcons.ColourPosition(_isDwarf, _top, _bottom, _book.Show(_isDwarf, Fitted(indication), _group));

    public override void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        var aspect = _book.Show(_isDwarf, Indication, _group);
        var lit = aspect.Light.Colour != HeadColour.Off && (!aspect.Light.Flashing || FlashOn);
        foreach (var (name, lamp) in _main) lamp.Wanted = lit && name == Letter(aspect.Light.Colour);
        Select(_target);

        foreach (var (marker, lamp) in _markers) lamp.On = (aspect.Markers & marker) != 0;

        base.Tick(deltaTime, settings, eye);
    }
}

/// <summary>
/// Upper quadrant semaphores. The arm turns, and the roundel that reaches the fixed lamp gives its colour at night. A head
/// that can only ever show red has no arm, just a red lamp.
/// </summary>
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

    /// <summary>The red lamps that stand in for arms, by head, from the top.</summary>
    private readonly List<(int Head, SignalLamp Lamp)> _redLamps = [];

    /// <summary>Which heads, from the top, are a red lamp.</summary>
    private readonly bool[] _plain;

    private const float PLATE_HEIGHT = 1.7f; // a standing person reads it
    private const string ARM_PAINT = "SignalArmRed";

    // A mast's number plate is far below its marker mount, which is up at the arms.
    protected override Vector3? NumberMount =>
        !Hung && !Dwarf && MarkerMount is { } mount ? new Vector3(mount.x, PLATE_HEIGHT, mount.z) : base.NumberMount;

    // There is no case to strap: in a tunnel the heads clamp to the post itself.
    protected override bool Clamped => true;

    // A distant's arm is yellow with a black stripe.
    protected override void PaintDistant()
    {
        foreach (var part in Parts)
        {
            var paint = part.Material switch { ARM_PAINT => "SignYellow", "SignWhite" => "SignalBlack", _ => null };
            if (part.Name == "Arm" && paint != null) part.Renderer.sharedMaterial = Models.GetMaterial(paint);
        }
    }

    /// <param name="dwarf">Whether this is a dwarf.</param>
    /// <param name="hung">Whether this is a mast hung on a wall.</param>
    /// <param name="colours">The roundels of each arm, from the top.</param>
    public SemaphoreStyle(bool dwarf, bool hung, string[] colours, ModelLibrary models, GameGlare glare, Transform root)
        : base(models, glare, root)
    {
        _plain = colours.Select(c => c == "R").ToArray();

        if (dwarf || hung)
        {
            var kinds = string.Concat(_plain.Select(plain => plain ? 'R' : 'A'));
            var body = SpawnDwarf($"Semaphore_Dwarf{colours.Length}" + (_plain.Contains(true) ? $"_{kinds}" : ""), hung);
            for (var i = 0; i < colours.Length; i++)
            {
                var lens = body.Renderer($"Lens_{i + 1}");
                if (_plain[i])
                {
                    AddRedLamp(i, lens);
                    continue;
                }

                var mount = colours.Length == 1 ? "Mount_Pivot"
                    : i == 0 ? "Mount_Pivot_Top"
                    : i == colours.Length - 1 ? "Mount_Pivot_Bottom"
                    : "Mount_Pivot_Middle";
                var roundels = string.Concat("GYRL".Where(colours[i].Contains));
                var arm = SpawnDwarf($"Semaphore_DwarfArm_{roundels}", hung, body.Mounts[mount]);
                AddArm(arm, Vector3.zero, lens);
            }

            return;
        }

        var mounts = SpawnMast(colours.Length, "SemaphoreMast");
        for (var i = 0; i < mounts.Length; i++)
        {
            if (_plain[i])
            {
                AddRedLamp(i, Spawn("Semaphore_Lamp", mounts[i]).Renderer("Lens_1"));
                continue;
            }

            var head = Spawn($"Semaphore_Square_{colours[i]}", mounts[i]);
            AddArm(head, head.Mounts["Mount_Pivot"], head.Renderer("Lens_1"));
        }
    }

    private void AddRedLamp(int head, MeshRenderer lens)
    {
        lens.sharedMaterial = Models.GetMaterial("SignalLens_Red");
        var lamp = SignalLamp.ForLens(lens, LampColours.Red, Glare);
        lamp.On = true;
        _redLamps.Add((head, lamp));
        Lamps.Add(lamp);
    }

    public override Sprite HoverImage(Indication indication) => HudIcons.Semaphore(Dwarf, IsDistant, _plain, HeadsFor(indication));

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
        _arms.Add(new Arm(_arms.Count + _redLamps.Count, pivot, lamp, glass, positions));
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
        foreach (var (head, lamp) in _redLamps) lamp.On = Lit(State(head));

        foreach (var arm in _arms)
        {
            var state = State(arm.Head);
            var target = Target(state);
            arm.Lamp.On = Lit(state);
            if (deltaTime > 0f)
                arm.Angle = Mathf.SmoothDamp(arm.Angle, target, ref arm.Speed, SMOOTH_TIME, MAX_SPEED, deltaTime);
            Pose(arm, settings, eye);
        }

        base.Tick(deltaTime, settings, eye);
    }

    private static bool Lit(HeadState state) => state.Colour != HeadColour.Off && (!state.Flashing || FlashOn);

    public override void Snap(Settings settings, Vector3 eye)
    {
        foreach (var (head, lamp) in _redLamps)
        {
            lamp.On = State(head).Colour != HeadColour.Off;
            lamp.Tick(10f, settings, eye);
        }

        foreach (var arm in _arms)
        {
            var state = State(arm.Head);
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

    private sealed class Arm(int head, Transform pivot, SignalLamp lamp, SpawnedPart[] glass,
                             (float Angle, string Glass, Color Colour)[] positions)
    {
        public readonly int Head = head;
        public readonly (float Angle, string Glass, Color Colour)[] Positions = positions;
        public readonly Transform Pivot = pivot;
        public readonly SignalLamp Lamp = lamp;
        public readonly SpawnedPart[] Glass = glass;
        public readonly MaterialPropertyBlock Properties = new();
        public float Angle;
        public float Speed;
    }
}
