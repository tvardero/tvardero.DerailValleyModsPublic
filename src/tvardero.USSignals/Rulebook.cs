using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
/// may have // comments. The README describes it. B&amp;O signals have their own files, see <see cref="CplRulebook" />.
/// </summary>
internal sealed class Rulebook
{
    private const string SIGNAL_TYPE = "signalType";
    private const string NAME = "name";
    private const string CLEAR = "Clear";
    private const string APPROACH = "Approach";
    private const string STOP = "Stop";
    private const string RESTRICTING = "Restricting";

    // The sets are grouped by the role of the signal. Intermediate and distant signals have rules still to come, so their
    // groups are not read.
    private const string CONTROL_POINT = "controlPoint";
    private const string ABS = "abs";
    private const string DISTANT = "distant";

    // Names for speed signalling: the speed at this signal, then what the next one calls for, such as "MediumApproachMedium".
    // Normal speed has no word of its own, a next signal at clear is just "Clear" and one at stop just "Approach".
    private static readonly string[] SpeedAspects =
    [
        ..from here in new[] { "", "Limited", "Medium", "Slow" }
        from next in new[] { CLEAR, "ApproachLimited", "ApproachMedium", "ApproachSlow", "ApproachRestricting", APPROACH }
        select here + next,
        RESTRICTING, STOP,
    ];

    // The models in the order of the file, which is the order they are tried in.
    private readonly List<(SignalType Type, Dictionary<string, HeadState[]> Rows)> _models = [];

    /// <summary>What the options list the rulebook as.</summary>
    public string Name { get; private set; } = "";

    public SignallingType Type { get; private set; }

    /// <summary>Whether distant signals are wanted: the file has their group. Nothing places them yet.</summary>
    public bool HasDistant { get; private set; }

    /// <summary>Whether intermediate block signals are wanted: the file has their group. Nothing places them yet.</summary>
    public bool HasAbs { get; private set; }

    /// <summary>Whether signals can follow this rulebook yet.</summary>
    public bool Usable => Type != SignallingType.Speed;

    /// <exception cref="JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var root = JObject.Parse(text);
        var rulebook = new Rulebook { Name = ReadName(root), Type = ReadType(root) };

        OnlyKeys(root, NAME, SIGNAL_TYPE, CONTROL_POINT, ABS, DISTANT);
        rulebook.HasDistant = root[DISTANT] != null;
        rulebook.HasAbs = root[ABS] != null;

        var types = (SignalType[])Enum.GetValues(typeof(SignalType));
        var sets = Object(root, CONTROL_POINT);
        OnlyKeys(sets, types.Select(t => t.Key()).ToArray());

        foreach (var model in sets.Properties())
        {
            var type = types.First(t => t.Key() == model.Name);
            rulebook._models.Add((type, Set(Object(sets, model.Name), type.Heads(), rulebook.Type)));
        }

        if (!rulebook._models.Any(m => !m.Type.IsDwarf())) throw Error(sets, "there is no mast model");
        if (!rulebook._models.Any(m => m.Type.IsDwarf())) throw Error(sets, "there is no dwarf model");

        return rulebook;
    }

    /// <summary>
    /// The model a signal is built as: the first mast or dwarf of the file that has a row for every aspect the signal can show.
    /// If none has, it is the first one with a restricting row, or else the first one, to stand at stop.
    /// </summary>
    /// <param name="dwarf">Whether a dwarf stands here.</param>
    /// <param name="possible">What a signal here can ever show.</param>
    public ModelChoice Choose(bool dwarf, IEnumerable<Indication> possible)
    {
        var needed = possible.Select(i => RowName(Type, i)).Distinct().ToArray();
        var models = _models.Where(m => m.Type.IsDwarf() == dwarf).ToArray();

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

    /// <summary>What each head of a model shows, from the top.</summary>
    public HeadState[] Show(SignalType type, Indication indication) => _models.First(m => m.Type == type).Rows[RowName(Type, indication)];

    /// <summary>The name of the row for an indication.</summary>
    public static string RowName(SignallingType type, Indication indication) => type != SignallingType.None
        ? indication.ToString()
        // Without a signalling type the route makes no difference.
        : indication switch
        {
            Indication.DivergingClear or Indication.ApproachDiverging or Indication.DivergingApproachDiverging => CLEAR,
            Indication.DivergingApproach => APPROACH,
            _ => indication.ToString(),
        };

    /// <summary>The rows a set of the signalling type may have.</summary>
    public static string[] RowNames(SignallingType type) => type switch
    {
        SignallingType.None => [CLEAR, APPROACH, STOP, RESTRICTING],
        SignallingType.Speed => SpeedAspects,
        _ => Enum.GetNames(typeof(Indication)),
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

    private static Dictionary<string, HeadState[]> Set(JObject set, int heads, SignallingType type)
    {
        var names = RowNames(type);
        OnlyKeys(set, names);
        // Which rows a model has decides where it can stand. Stop is what every signal needs.
        if (set[STOP] == null) throw Error(set, $"there is no {STOP}");
        return Rows(set, names, token => Lights(token, heads));
    }

    /// <summary>
    /// Reads the rows a set has of the names. A row is either what the signal shows, or the name of another row of the set whose
    /// aspect it shows instead, which may again name another one.
    /// </summary>
    internal static Dictionary<string, T> Rows<T>(JObject set, string[] names, Func<JToken, T> read)
    {
        var rows = new Dictionary<string, T>();
        foreach (var name in names)
        {
            if (set[name] is not { } token) continue;

            var passed = new HashSet<string> { name };
            while (token.Type == JTokenType.String)
            {
                var other = (string)token!;
                var next = set[other] ?? throw Error(token, $"there is no \"{other}\" in this set to show instead");
                if (!passed.Add(other)) throw Error(token, $"{string.Join(", ", passed)} only replace each other");
                token = next;
            }

            rows[name] = read(token);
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
