using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using tvardero.USSignals.Placement;

namespace tvardero.USSignals;

/// <summary>What a rulebook's signals tell the driver, which decides the aspect names it has.</summary>
internal enum SignallingType
{
    /// <summary>Only whether to go on, or at restricting: neither the route nor a speed.</summary>
    None,

    /// <summary>The speed to run at. The mod cannot work out route speeds yet, so such a rulebook is checked but not used.</summary>
    Speed,

    /// <summary>Which way the route goes.</summary>
    Route,
}

/// <summary>
/// The model for a signal. If no model fits, <paramref name="Unfit" /> is the aspect set none was found for, and the signal stays
/// at stop, or restricting while reserved if <paramref name="CanRestrict" />.
/// </summary>
internal readonly record struct ModelChoice(SignalType Type, string[]? Unfit = null, bool CanRestrict = false);

/// <summary>
/// The signal models a signal can be built as, with what their heads show for each indication, read from a JSON file that
/// may have // comments. docs/Adding-a-rulebook.md describes it. B&amp;O signals have their own files, see <see cref="CplRulebook" />.
/// </summary>
internal sealed class Rulebook
{
    private const string SIGNAL_TYPE = "signalType";
    private const string NAME = "name";
    private const string VARIABLES = "signalPlacementVariables";
    private const string CLEAR = "Clear";
    private const string APPROACH = "Approach";
    private const string STOP = "Stop";
    private const string RESTRICTING = "Restricting";
    private const string STOP_AND_PROCEED = "StopAndProceed";

    // The sets are grouped by the role of the signal.
    private const string CONTROL_POINT = "controlPoint";
    private const string ABS = "abs";
    private const string DISTANT = "distant";

    // What a distant says of the next signal, by signalling type.
    private static readonly string[] DistantSpeedAspects =
    [
        "ApproachClear", "ApproachLimited", "ApproachMedium", "ApproachSlow", "ApproachRestricting", "ApproachDiverging", APPROACH,
    ];

    // What an intermediate signal shows with speed signalling. Approach[Speed] is for the last one before a diverging route.
    private static readonly string[] IntermediateSpeedAspects =
    [
        CLEAR, nameof(Indication.AdvanceApproach), "ApproachLimited", "ApproachMedium", "ApproachSlow", APPROACH, STOP_AND_PROCEED,
    ];

    // Names for speed signalling: the speed at this signal, then what the next one calls for, such as "MediumApproachMedium".
    // Normal speed has no word of its own, a next signal at clear is just "Clear" and one at stop just "Approach".
    private static readonly string[] SpeedAspects =
    [
        ..from here in new[] { "", "Limited", "Medium", "Slow" }
        from next in new[] { CLEAR, "ApproachLimited", "ApproachMedium", "ApproachSlow", "ApproachRestricting", APPROACH }
        select here + next,
        RESTRICTING, STOP,
    ];

    // A model without a row for one of these shows another aspect for it, see Find.
    private static readonly string[] Optional =
    [
        nameof(Indication.ApproachRestricting), nameof(Indication.DivergingApproachRestricting),
        nameof(Indication.AdvanceApproachRestricting), nameof(Indication.AdvanceApproachDiverging),
    ];

    // The models in the order of the file, which is the order they are tried in.
    private readonly List<(SignalType Type, Dictionary<string, HeadState[]> Rows, Dictionary<string, string> ShownAs)> _models = [];

    private readonly List<(SignalType Type, Dictionary<string, HeadState[]> Rows, Dictionary<string, string> ShownAs)> _distants = [];

    private readonly List<(SignalType Type, Dictionary<string, HeadState[]> Rows, Dictionary<string, string> ShownAs)> _intermediates = [];

    /// <summary>What the options list the rulebook as.</summary>
    public string Name { get; private set; } = "";

    public SignallingType Type { get; private set; }

    internal SignalPlacementVariables Variables { get; private set; } = new();

    /// <summary>Whether distant signals are wanted: the file has their group.</summary>
    public bool HasDistant => _distants.Count > 0;

    /// <summary>Whether intermediate block signals are wanted: the file has their group.</summary>
    public bool HasAbs => _intermediates.Count > 0;

    /// <summary>Whether signals can follow this rulebook yet.</summary>
    public bool Usable => Type != SignallingType.Speed;

    /// <exception cref="JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var root = JObject.Parse(text);
        var rulebook = new Rulebook { Name = ReadName(root), Type = ReadType(root) };

        OnlyKeys(root, NAME, SIGNAL_TYPE, VARIABLES, CONTROL_POINT, ABS, DISTANT);
        if (root[VARIABLES] != null) rulebook.Variables = ReadVariables(Object(root, VARIABLES));

        var types = (SignalType[])Enum.GetValues(typeof(SignalType));
        var sets = Object(root, CONTROL_POINT);
        OnlyKeys(sets, types.Select(t => t.Key()).ToArray());

        foreach (var model in sets.Properties())
        {
            var type = types.First(t => t.Key() == model.Name);
            var shownAs = new Dictionary<string, string>();
            rulebook._models.Add((type, Set(Object(sets, model.Name), type.Heads(), rulebook.Type, shownAs), shownAs));
        }

        if (!rulebook._models.Any(m => !m.Type.IsDwarf())) throw Error(sets, "there is no mast model");
        if (!rulebook._models.Any(m => m.Type.IsDwarf())) throw Error(sets, "there is no dwarf model");

        if (root[DISTANT] != null) rulebook.ReadDistants(Object(root, DISTANT));
        if (root[ABS] != null) rulebook.ReadIntermediates(Object(root, ABS));
        // Placement has to know too, and so do multiplayer clients, which are sent the variables.
        rulebook.Variables = rulebook.Variables with { Intermediates = rulebook.HasAbs };

        return rulebook;
    }

    private static SignalPlacementVariables ReadVariables(JObject set)
    {
        var properties = typeof(SignalPlacementVariables).GetProperties()
                                                         .Where(p => p.CanWrite && p.Name != nameof(SignalPlacementVariables.Intermediates))
                                                         .ToDictionary(p => Key(p.Name));
        OnlyKeys(set, properties.Keys.Concat(SignalPlacementVariables.Retired).ToArray());

        var variables = new SignalPlacementVariables();
        foreach (var entry in set.Properties())
        {
            if (!properties.TryGetValue(entry.Name, out var property)) continue;
            var whole = property.PropertyType == typeof(int);
            var number = entry.Value.Type == JTokenType.Integer || (!whole && entry.Value.Type == JTokenType.Float)
                ? (double)entry.Value
                : 0.0;
            if (number <= 0.0) throw Error(entry.Value, $"expected a {(whole ? "whole number" : "number")} above zero");
            property.SetValue(variables, Convert.ChangeType(number, property.PropertyType));
        }

        if (variables.AbsStates is not (3 or 4)) throw Error(set, $"{Key(nameof(variables.AbsStates))} must be 3 or 4");

        return variables.MinDistantDistance <= variables.MaxDistantDistance
            ? variables
            : throw Error(set, $"{Key(nameof(variables.MinDistantDistance))} ({variables.MinDistantDistance}) is above "
                               + $"{Key(nameof(variables.MaxDistantDistance))} ({variables.MaxDistantDistance})");

        static string Key(string property) => char.ToLowerInvariant(property[0]) + property.Substring(1);
    }

    /// <summary>Distants are masts only, and every model needs Approach, their most restrictive aspect.</summary>
    private void ReadDistants(JObject sets)
    {
        var types = ((SignalType[])Enum.GetValues(typeof(SignalType))).Where(t => !t.IsDwarf()).ToArray();
        OnlyKeys(sets, types.Select(t => t.Key()).ToArray());

        foreach (var model in sets.Properties())
        {
            var type = types.First(t => t.Key() == model.Name);
            var set = Object(sets, model.Name);
            var names = DistantRowNames(Type);
            OnlyKeys(set, names);
            if (set[APPROACH] == null) throw Error(set, $"there is no {APPROACH}");
            var shownAs = new Dictionary<string, string>();
            _distants.Add((type, Rows(set, names, token => Lights(token, type.Heads()), shownAs), shownAs));
        }

        if (_distants.Count == 0) throw Error(sets, "there is no mast model");
    }

    /// <summary>
    /// Intermediate signals are masts only. Every model needs Clear, Approach and StopAndProceed, and with four state block
    /// signalling AdvanceApproach too.
    /// </summary>
    private void ReadIntermediates(JObject sets)
    {
        var types = ((SignalType[])Enum.GetValues(typeof(SignalType))).Where(t => !t.IsDwarf()).ToArray();
        OnlyKeys(sets, types.Select(t => t.Key()).ToArray());

        foreach (var model in sets.Properties())
        {
            var type = types.First(t => t.Key() == model.Name);
            var set = Object(sets, model.Name);
            var names = IntermediateRowNames(Type);
            OnlyKeys(set, names);
            string[] required = Variables.AbsStates == 4
                ? [CLEAR, nameof(Indication.AdvanceApproach), APPROACH, STOP_AND_PROCEED]
                : [CLEAR, APPROACH, STOP_AND_PROCEED];
            foreach (var name in required)
                if (set[name] == null) throw Error(set, $"there is no {name}");
            var shownAs = new Dictionary<string, string>();
            _intermediates.Add((type, Rows(set, names, token => Lights(token, type.Heads()), shownAs), shownAs));
        }

        if (_intermediates.Count == 0) throw Error(sets, "there is no mast model");
    }

    /// <summary>
    /// The model an intermediate signal is built as: the first with a row for everything it can show, or else the first with all
    /// but the <see cref="Optional" /> ones, or else also all but ApproachDiverging, which then shows Approach.
    /// </summary>
    public ModelChoice ChooseIntermediate(IEnumerable<Indication> possible)
    {
        var needed = possible.Select(i => RowName(Type, i)).Distinct().ToArray();

        foreach (var model in _intermediates)
            if (needed.All(model.Rows.ContainsKey))
                return new ModelChoice(model.Type);

        foreach (var model in _intermediates)
            if (needed.All(n => Optional.Contains(n) || model.Rows.ContainsKey(n)))
                return new ModelChoice(model.Type);

        foreach (var model in _intermediates)
            if (needed.All(n => n is nameof(Indication.ApproachDiverging) || Optional.Contains(n) || model.Rows.ContainsKey(n)))
                return new ModelChoice(model.Type);

        return new ModelChoice(_intermediates[0].Type);
    }

    /// <summary>The model a distant signal is built as, chosen as for <see cref="Choose" />.</summary>
    public ModelChoice ChooseDistant(IEnumerable<Indication> possible)
    {
        var needed = possible.Select(i => RowName(Type, i, true)).Distinct().ToArray();

        foreach (var model in _distants)
            if (needed.All(model.Rows.ContainsKey))
                return new ModelChoice(model.Type);

        return new ModelChoice(_distants[0].Type, needed);
    }

    /// <summary>
    /// The model a signal is built as: the first mast or dwarf of the file that has a row for every aspect the signal can show.
    /// If none has, it is the first one with a restricting row, or else the first one, to stand at stop.
    /// </summary>
    /// <param name="dwarf">Whether a dwarf stands here.</param>
    /// <param name="possible">What a signal here can ever show.</param>
    public ModelChoice Choose(bool dwarf, IEnumerable<Indication> possible)
    {
        // A model without AdvanceApproach shows Approach for it, so it decides nothing.
        var needed = possible.Where(i => i != Indication.AdvanceApproach).Select(i => RowName(Type, i)).Distinct().ToArray();
        var models = _models.Where(m => m.Type.IsDwarf() == dwarf).ToArray();

        foreach (var model in models)
            if (needed.All(model.Rows.ContainsKey))
                return new ModelChoice(model.Type);

        // A model without these shows another aspect for them, so a rulebook that has no rows for them can still be followed.
        needed = needed.Where(n => !Optional.Contains(n)).ToArray();
        foreach (var model in models)
            if (needed.All(model.Rows.ContainsKey))
                return new ModelChoice(model.Type);

        foreach (var model in models)
            if (model.Rows.ContainsKey(RESTRICTING))
                return new ModelChoice(model.Type, needed, true);

        return new ModelChoice(models[0].Type, needed);
    }

    /// <summary>
    /// The heads of a model that are built: the first, counted from the top, and how many. A head that would only be a steady red
    /// lamp is left off, from the bottom of a mast up to twice and from the top of a dwarf once. One head always stays.
    /// </summary>
    /// <param name="shown">What the model's heads show for everything the signal can show.</param>
    public static (int First, int Count) KeptHeads(bool dwarf, HeadState[][] shown)
    {
        var first = 0;
        var count = shown[0].Length;
        if (dwarf)
        {
            if (count > 1 && OnlyRed(0)) (first, count) = (1, count - 1);
        }
        else
        {
            for (var dropped = 0; dropped < 2 && count > 1 && OnlyRed(count - 1); dropped++) count--;
        }

        return (first, count);

        // A flashing red tells something, so its head stays.
        bool OnlyRed(int head) => shown.All(s => s[head] is { Flashing: false, Colour: HeadColour.Red or HeadColour.Off });
    }

    /// <summary>
    /// What the kept heads show. A dwarf that lost its top head takes over that head's red where its own head would be off, so
    /// that it never stands dark at stop.
    /// </summary>
    public static HeadState[] Reduce(HeadState[] heads, int first, int count)
    {
        var kept = heads.Skip(first).Take(count).ToArray();
        if (first > 0 && kept[0].Colour == HeadColour.Off && heads[0].Colour == HeadColour.Red) kept[0] = heads[0];
        return kept;
    }

    /// <summary>The models of a group, in the order of the file.</summary>
    public IEnumerable<SignalType> Models(SignalGroup group) => Of(group).Select(m => m.Type);

    /// <summary>Whether a model has a row of its own for an indication.</summary>
    public bool Has(SignalType type, Indication indication, SignalGroup group) =>
        Of(group).First(m => m.Type == type).Rows.ContainsKey(RowName(Type, indication, group == SignalGroup.Distant));

    private List<(SignalType Type, Dictionary<string, HeadState[]> Rows, Dictionary<string, string> ShownAs)> Of(SignalGroup group) =>
        group switch
        {
            SignalGroup.Distant => _distants,
            SignalGroup.Intermediate => _intermediates,
            _ => _models,
        };

    /// <summary>What each head of a model shows, from the top.</summary>
    public HeadState[] Show(SignalType type, Indication indication, SignalGroup group = SignalGroup.ControlPoint) =>
        Find(type, indication, group, out var row).Rows[row];

    /// <summary>The name of the aspect a model shows for an indication: another one than asked for if its row points there.</summary>
    public string ShownName(SignalType type, Indication indication, SignalGroup group = SignalGroup.ControlPoint) =>
        Find(type, indication, group, out var row).ShownAs[row];

    private (SignalType Type, Dictionary<string, HeadState[]> Rows, Dictionary<string, string> ShownAs) Find(
        SignalType type, Indication indication, SignalGroup group, out string row)
    {
        var model = Of(group).First(m => m.Type == type);
        row = RowName(Type, indication, group == SignalGroup.Distant);
        // The rows a model may be without.
        if (!model.Rows.ContainsKey(row) && indication is Indication.AdvanceApproach or Indication.ApproachDiverging)
            row = APPROACH;
        if (!model.Rows.ContainsKey(row))
            row = indication switch
            {
                Indication.AdvanceApproachDiverging => CLEAR,
                Indication.ApproachRestricting => APPROACH,
                Indication.DivergingApproachRestricting => nameof(Indication.DivergingApproach),
                // Only intermediate signals show advance approach in its place: others know nothing of it here.
                Indication.AdvanceApproachRestricting when group == SignalGroup.Intermediate
                                                           && model.Rows.ContainsKey(nameof(Indication.AdvanceApproach)) =>
                    nameof(Indication.AdvanceApproach),
                Indication.AdvanceApproachRestricting => CLEAR,
                _ => row,
            };
        return model;
    }

    /// <summary>The name of the row for an indication.</summary>
    public static string RowName(SignallingType type, Indication indication, bool distant = false) => type != SignallingType.None
        ? indication.ToString()
        // Without a signalling type the route makes no difference.
        : indication switch
        {
            // On a distant, which has no Clear.
            Indication.ApproachDiverging when distant => nameof(Indication.ApproachClear),
            Indication.DivergingClear or Indication.ApproachDiverging or Indication.DivergingApproachDiverging
                or Indication.AdvanceApproachDiverging => CLEAR,
            Indication.DivergingApproach or Indication.DivergingApproachRestricting => APPROACH,
            Indication.ApproachRestricting when !distant => APPROACH,
            _ => indication.ToString(),
        };

    /// <summary>The rows a set of the signalling type may have.</summary>
    public static string[] RowNames(SignallingType type) => type switch
    {
        SignallingType.None => [CLEAR, nameof(Indication.AdvanceApproach), APPROACH, STOP, RESTRICTING],
        SignallingType.Speed => SpeedAspects,
        _ => Enum.GetNames(typeof(Indication))
                 .Except([nameof(Indication.ApproachClear), STOP_AND_PROCEED])
                 .ToArray(),
    };

    /// <summary>The rows an intermediate set of the signalling type may have.</summary>
    public static string[] IntermediateRowNames(SignallingType type) => type switch
    {
        SignallingType.None => [CLEAR, nameof(Indication.AdvanceApproach), APPROACH, STOP_AND_PROCEED],
        SignallingType.Speed => IntermediateSpeedAspects,
        _ =>
        [
            CLEAR, nameof(Indication.AdvanceApproach), nameof(Indication.AdvanceApproachDiverging),
            nameof(Indication.ApproachDiverging), nameof(Indication.ApproachRestricting),
            nameof(Indication.AdvanceApproachRestricting), APPROACH, STOP_AND_PROCEED,
        ],
    };

    /// <summary>The rows a distant set of the signalling type may have.</summary>
    public static string[] DistantRowNames(SignallingType type) => type switch
    {
        SignallingType.None => [nameof(Indication.ApproachClear), nameof(Indication.ApproachRestricting), APPROACH],
        SignallingType.Speed => DistantSpeedAspects,
        _ =>
        [
            nameof(Indication.ApproachClear), nameof(Indication.ApproachDiverging), nameof(Indication.ApproachRestricting), APPROACH,
        ],
    };

    /// <summary>What a player should know about a rulebook that loads, or null.</summary>
    public string? Warning() =>
        Usable ? null : $"Speed signalling is not available yet, so signals show \"{Rulebooks.DEFAULT}\".";

    internal static string ReadName(JObject root)
    {
        var token = root[NAME] ?? throw Error(root, $"there is no \"{NAME}\"");
        var name = token.Type == JTokenType.String ? ((string)token!).Trim() : "";
        return name.Length > 0 ? name : throw Error(token, "expected the name of the rulebook in quotes");
    }

    internal static SignallingType ReadType(JObject root)
    {
        var token = root[SIGNAL_TYPE] ?? throw Error(root, $"there is no \"{SIGNAL_TYPE}\"");
        return (token.Type == JTokenType.String ? (string)token! : "") switch
        {
            "none" => SignallingType.None,
            "speed" => SignallingType.Speed,
            "route" => SignallingType.Route,
            _ => throw Error(token, "expected \"none\", \"speed\" or \"route\""),
        };
    }

    private static Dictionary<string, HeadState[]> Set(JObject set, int heads, SignallingType type,
                                                     Dictionary<string, string> shownAs)
    {
        var names = RowNames(type);
        OnlyKeys(set, names);
        // Which rows a model has decides where it can stand. Stop is what every signal needs.
        if (set[STOP] == null) throw Error(set, $"there is no {STOP}");
        return Rows(set, names, token => Lights(token, heads), shownAs);
    }

    /// <summary>
    /// Reads the rows a set has of the names. A row is either what the signal shows, or the name of another row of the set whose
    /// aspect it shows instead, which may again name another one.
    /// </summary>
    internal static Dictionary<string, T> Rows<T>(JObject set, string[] names, Func<JToken, T> read,
                                                  Dictionary<string, string> shownAs)
    {
        var rows = new Dictionary<string, T>();
        foreach (var name in names)
        {
            if (set[name] is not { } token) continue;

            var passed = new HashSet<string> { name };
            var shown = name;
            while (token.Type == JTokenType.String)
            {
                var other = (string)token!;
                shown = other;
                var next = set[other] ?? throw Error(token, $"there is no \"{other}\" in this set to show instead");
                if (!passed.Add(other)) throw Error(token, $"{string.Join(", ", passed)} only replace each other");
                token = next;
            }

            rows[name] = read(token);
            shownAs[name] = shown;
        }

        return rows;
    }

    private static HeadState[] Lights(JToken token, int heads)
    {
        if (token is not JArray list || list.Count != heads)
            throw Error(token, $"expected a list in [ ] of {heads}, one for each head from the top");

        return list.Select(Head).ToArray();
    }

    internal static HeadState Head(JToken token)
    {
        var word = token.Type == JTokenType.String ? (string)token! : "";
        return word.ToUpperInvariant() switch
        {
            "R" => new HeadState(HeadColour.Red),
            "Y" => new HeadState(HeadColour.Yellow),
            "G" => new HeadState(HeadColour.Green),
            "L" => new HeadState(HeadColour.Lunar),
            "O" => new HeadState(HeadColour.Off),
            "FR" => new HeadState(HeadColour.Red, true),
            "FY" => new HeadState(HeadColour.Yellow, true),
            "FG" => new HeadState(HeadColour.Green, true),
            "FL" => new HeadState(HeadColour.Lunar, true),
            _ => throw Error(token, "expected R, Y, G, L, O, FR, FY, FG or FL"),
        };
    }

    internal static JObject Object(JObject parent, string key)
    {
        var token = parent[key] ?? throw Error(parent, $"there is no \"{key}\"");
        return token as JObject ?? throw Error(token, "expected an object in { }");
    }

    /// <summary>Catches misspelled names, which would otherwise be silently ignored.</summary>
    internal static void OnlyKeys(JObject parent, params string[] keys)
    {
        foreach (var property in parent.Properties())
            if (!keys.Contains(property.Name))
                throw Error(property, $"unknown name, expected one of: {string.Join(", ", keys)}");
    }

    internal static FormatException Error(JToken at, string problem)
    {
        var where = at.Path.Length > 0 ? at.Path : "top level";
        return new FormatException($"Line {((IJsonLineInfo)at).LineNumber}, {where}: {problem}.");
    }
}
