using System.Text.RegularExpressions;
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
/// What the heads of a signal show for each indication, with a set for each <see cref="SignalType" />, read from a JSON file. The
/// README describes it. B&amp;O signals have their own aspects and do not use it.
/// </summary>
internal sealed class Rulebook
{
    private const string SIGNAL_TYPE = "signalType";
    private const string ADD_DISTANT_SIGNALS = "addDistantSignals";
    private const string ADD_ABS = "addAbs";
    private const string MATRIX = "matrix";
    private const string DESCRIPTION = "description";
    private const string CLEAR = "Clear";
    private const string APPROACH = "Approach";
    private const string STOP = "Stop";
    private const string RESTRICTING = "Restricting";

    // Sets for intermediate and distant signals, whose rules are still to come. They are not read.
    private static readonly Regex Reserved = new("^(abs[1-9][0-9]*|distant)$");

    // A speed set is a matrix: the speed at this signal by what the next one calls for. Its shape waits for the user's own matrix,
    // so it is all described here and read by SpeedRows.
    private static readonly string[] ThisSpeeds = ["Normal", "Limited", "Medium", "Slow"];
    private static readonly string[] NextCalls = [CLEAR, "Limited", "Medium", "Slow", RESTRICTING, STOP];

    // A row has a head for each of the signal's, from the top.
    private readonly Dictionary<SignalType, Dictionary<string, HeadState[]>> _sets = [];

    public SignallingType Type { get; private set; }

    /// <summary>Whether distant signals are wanted. Nothing places them yet.</summary>
    public bool AddDistantSignals { get; private set; }

    /// <summary>Whether intermediate block signals are wanted. Nothing places them yet.</summary>
    public bool AddAbs { get; private set; }

    /// <summary>Whether signals of this rulebook can show restricting at all.</summary>
    public bool HasRestricting => Type != SignallingType.None;

    /// <summary>Whether signals can follow this rulebook yet.</summary>
    public bool Usable => Type != SignallingType.Speed;

    /// <exception cref="JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var root = JObject.Parse(text);
        var rulebook = new Rulebook { Type = ReadType(root) };

        rulebook.AddDistantSignals = Flag(root, ADD_DISTANT_SIGNALS);
        rulebook.AddAbs = Flag(root, ADD_ABS);

        var types = (SignalType[])Enum.GetValues(typeof(SignalType));
        foreach (var property in root.Properties())
            if (property.Name is not (SIGNAL_TYPE or ADD_DISTANT_SIGNALS or ADD_ABS or DESCRIPTION) && !types.Any(t => t.Key() == property.Name)
                && !Reserved.IsMatch(property.Name))
                throw Error(property, $"unknown name, expected one of: {SIGNAL_TYPE}, {ADD_DISTANT_SIGNALS}, {ADD_ABS}, {DESCRIPTION}, "
                                      + $"{string.Join(", ", types.Select(t => t.Key()))}, abs1, abs2..., distant");

        foreach (var type in types)
        {
            if (root[type.Key()] == null)
            {
                if (SignalTypes.InUse.Contains(type)) throw Error(root, $"there is no \"{type.Key()}\"");
                continue;
            }

            rulebook._sets[type] = Set(Object(root, type.Key()), type.Heads(), rulebook.Type);
        }

        return rulebook;
    }

    /// <summary>
    /// The set a signal follows. It is its own type's, unless the signal can show restricting and that set has no row for it:
    /// then the next bigger set that has one.
    /// </summary>
    /// <returns>Null if the signal needs restricting and no set from its type up has it.</returns>
    public SignalType? SetFor(SignalType type, bool restricting)
    {
        if (!restricting) return type;

        for (SignalType? candidate = type; candidate is { } set; candidate = set.Bigger())
            if (_sets.TryGetValue(set, out var rows) && rows.ContainsKey(RESTRICTING))
                return set;

        return null;
    }

    /// <summary>What each head shows, from the top.</summary>
    public HeadState[] Show(SignalType set, Indication indication)
    {
        // Without a signalling type there is only whether to go on.
        var name = Type != SignallingType.None
            ? indication.ToString()
            : indication switch
            {
                Indication.DivergingClear => CLEAR,
                Indication.DivergingApproach => APPROACH,
                Indication.Restricting => STOP,
                _ => indication.ToString(),
            };
        return _sets[set][name];
    }

    /// <summary>What a player should know about a rulebook that loads, or null.</summary>
    public string? Warning()
    {
        if (!Usable) return $"Speed signalling is not available yet, so signals show \"{Rulebooks.DEFAULT}\".";
        if (!HasRestricting) return null;

        var without = SignalTypes.InUse.Where(type => SetFor(type, true) == null).Select(type => type.Key()).ToArray();
        return without.Length == 0
            ? null
            : $"There is no Restricting for {string.Join(", ", without)}, so those signals stay at stop instead.";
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

    private static bool Flag(JObject root, string key)
    {
        if (root[key] is not { } token) return false;
        return token.Type == JTokenType.Boolean ? (bool)token : throw Error(token, "expected true or false");
    }

    private static Dictionary<string, HeadState[]> Set(JObject set, int heads, SignallingType type)
    {
        var rows = new Dictionary<string, HeadState[]>();

        if (type == SignallingType.Speed)
        {
            OnlyKeys(set, MATRIX, RESTRICTING, STOP, DESCRIPTION);
            SpeedRows(Object(set, MATRIX), heads, rows);
            Read(set, RESTRICTING, false);
            Read(set, STOP, true);
            return rows;
        }

        var names = type == SignallingType.None ? [CLEAR, APPROACH, STOP] : Enum.GetNames(typeof(Indication));
        OnlyKeys(set, [..names, DESCRIPTION]);
        foreach (var name in names) Read(set, name, name != RESTRICTING);
        return rows;

        void Read(JObject from, string name, bool required)
        {
            if (from[name] is { } token) rows[name] = Lights(token, heads);
            else if (required) throw Error(from, $"there is no {name}");
        }
    }

    /// <summary>The cells of the matrix, under names such as "Medium/Stop". Any of them may be left out.</summary>
    private static void SpeedRows(JObject matrix, int heads, Dictionary<string, HeadState[]> rows)
    {
        OnlyKeys(matrix, ThisSpeeds);
        foreach (var speed in ThisSpeeds)
        {
            if (matrix[speed] == null) continue;
            var row = Object(matrix, speed);
            OnlyKeys(row, NextCalls);
            foreach (var cell in row.Properties()) rows[$"{speed}/{cell.Name}"] = Lights(cell.Value, heads);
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
