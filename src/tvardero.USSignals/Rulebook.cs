using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace tvardero.USSignals;

/// <summary>What a rulebook's signals tell the driver, which decides the aspect names it has.</summary>
internal enum SignallingType
{
    /// <summary>Only whether to go on: neither the route nor a speed, and no restricting.</summary>
    None,

    /// <summary>The speed to run at. The mod cannot work out route speeds yet, so such a rulebook is checked but not used.</summary>
    Speed,

    /// <summary>Which way the route goes.</summary>
    Route,
}

/// <summary>
/// What the heads of a signal show for each indication, with a set for each <see cref="SignalType" />, read from a JSON file that
/// may have // comments. The README describes it. B&amp;O signals have their own aspects and do not use it.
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

    // The aspects a set may leave out, each with the nearest more restrictive one. A signal that can show one of them moves up
    // to a bigger set that has it, and if none has, shows the other.
    private static readonly Dictionary<Indication, Indication> Optional = new()
    {
        [Indication.ApproachDiverging] = Indication.Approach,
        [Indication.DivergingApproachDiverging] = Indication.DivergingApproach,
        [Indication.Restricting] = Indication.Stop,
    };

    // A row has a head for each of the signal's, from the top.
    private readonly Dictionary<SignalType, Dictionary<string, HeadState[]>> _sets = [];

    /// <summary>What the options list the rulebook as.</summary>
    public string Name { get; private set; } = "";

    public SignallingType Type { get; private set; }

    /// <summary>Whether distant signals are wanted: the file has their group. Nothing places them yet.</summary>
    public bool HasDistant { get; private set; }

    /// <summary>Whether intermediate block signals are wanted: the file has their group. Nothing places them yet.</summary>
    public bool HasAbs { get; private set; }

    /// <summary>Whether signals of this rulebook can show restricting at all.</summary>
    public bool HasRestricting => Type != SignallingType.None;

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

        foreach (var type in types)
        {
            if (sets[type.Key()] == null)
            {
                if (SignalTypes.InUse.Contains(type)) throw Error(sets, $"there is no \"{type.Key()}\"");
                continue;
            }

            rulebook._sets[type] = Set(Object(sets, type.Key()), type.Heads(), rulebook.Type);
        }

        return rulebook;
    }

    /// <summary>
    /// The set a signal follows. It is its own type's, unless the signal can show an aspect that set has no row for: then the
    /// next bigger set that has one.
    /// </summary>
    /// <param name="type">The type decided for the signal.</param>
    /// <param name="possible">What the signal can ever show.</param>
    public SignalType SetFor(SignalType type, IEnumerable<Indication> possible) =>
        // Without a signalling type, none of the optional aspects is ever shown.
        Type == SignallingType.None
            ? type
            : possible.Where(Optional.ContainsKey).Select(indication => Having(type, indication) ?? type).Append(type).Max();

    /// <summary>The first set from a type up that has the aspect.</summary>
    private SignalType? Having(SignalType type, Indication indication)
    {
        for (SignalType? candidate = type; candidate is { } set; candidate = set.Bigger())
            if (_sets.TryGetValue(set, out var rows) && rows.ContainsKey(indication.ToString()))
                return set;

        return null;
    }

    /// <summary>What each head shows, from the top.</summary>
    public HeadState[] Show(SignalType set, Indication indication)
    {
        // Without a signalling type there is only whether to go on.
        if (Type == SignallingType.None)
            return _sets[set][indication switch
            {
                Indication.DivergingClear => CLEAR,
                Indication.DivergingApproach => APPROACH,
                // The next signal is not at stop, so these are clear.
                Indication.ApproachDiverging or Indication.DivergingApproachDiverging => CLEAR,
                Indication.Restricting => STOP,
                _ => indication.ToString(),
            }];

        return _sets[set].TryGetValue(indication.ToString(), out var heads) ? heads : Show(set, Optional[indication]);
    }

    /// <summary>What a player should know about a rulebook that loads, or null.</summary>
    public string? Warning()
    {
        if (!Usable) return $"Speed signalling is not available yet, so signals show \"{Rulebooks.DEFAULT}\".";
        if (Type == SignallingType.None) return null;

        var missing = Optional.Keys
            .Select(indication => (indication, types: SignalTypes.InUse.Where(type => Having(type, indication) == null).ToArray()))
            .Where(m => m.types.Length > 0)
            .Select(m => $"{m.indication} for {string.Join(", ", m.types.Select(type => type.Key()))}")
            .ToArray();
        return missing.Length == 0
            ? null
            : $"There is no {string.Join("; no ", missing)}. Those signals show something more restrictive instead.";
    }

    private static string ReadName(JObject root)
    {
        var token = root[NAME] ?? throw Error(root, $"there is no \"{NAME}\"");
        var name = token.Type == JTokenType.String ? ((string)token!).Trim() : "";
        return name.Length > 0 ? name : throw Error(token, "expected the name of the rulebook in quotes");
    }

    private static SignallingType ReadType(JObject root)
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
        var rows = new Dictionary<string, HeadState[]>();

        var names = type switch
        {
            SignallingType.None => [CLEAR, APPROACH, STOP],
            SignallingType.Speed => SpeedAspects,
            _ => Enum.GetNames(typeof(Indication)),
        };
        OnlyKeys(set, names);
        // A signal cannot show every combination of speeds, so only stop is certain to be needed.
        foreach (var name in names) Read(set, name, type == SignallingType.Speed ? name == STOP : !Optional.Keys.Any(o => o.ToString() == name));
        return rows;

        void Read(JObject from, string name, bool required)
        {
            if (from[name] is { } token) rows[name] = Lights(token, heads);
            else if (required) throw Error(from, $"there is no {name}");
        }
    }

    private static HeadState[] Lights(JToken token, int heads)
    {
        if (token is not JArray list || list.Count != heads)
            throw Error(token, $"expected a list in [ ] of {heads}, one for each head from the top");

        return list.Select(Head).ToArray();
    }

    private static HeadState Head(JToken token)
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

    private static JObject Object(JObject parent, string key)
    {
        var token = parent[key] ?? throw Error(parent, $"there is no \"{key}\"");
        return token as JObject ?? throw Error(token, "expected an object in { }");
    }

    /// <summary>Catches misspelled names, which would otherwise be silently ignored.</summary>
    private static void OnlyKeys(JObject parent, params string[] keys)
    {
        foreach (var property in parent.Properties())
            if (!keys.Contains(property.Name))
                throw Error(property, $"unknown name, expected one of: {string.Join(", ", keys)}");
    }

    private static FormatException Error(JToken at, string problem)
    {
        var where = at.Path.Length > 0 ? at.Path : "top level";
        return new FormatException($"Line {((IJsonLineInfo)at).LineNumber}, {where}: {problem}.");
    }
}
