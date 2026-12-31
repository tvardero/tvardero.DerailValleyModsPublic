using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace tvardero.USSignals;

/// <summary>
/// What the heads of a signal show for each indication, with a set for each <see cref="SignalType" />, read from a JSON file. The
/// README describes it. B&amp;O signals have their own aspects and do not use it.
/// </summary>
internal sealed class Rulebook
{
    private const string DESCRIPTION = "description";

    // A row has a head for each of the signal's, from the top.
    private readonly Dictionary<SignalType, Dictionary<Indication, HeadState[]>> _sets = [];

    /// <exception cref="JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var root = JObject.Parse(text);
        var types = (SignalType[])Enum.GetValues(typeof(SignalType));
        OnlyKeys(root, [..types.Select(t => t.Key()), DESCRIPTION]);

        var rulebook = new Rulebook();
        foreach (var type in types)
        {
            if (root[type.Key()] == null)
            {
                if (SignalTypes.InUse.Contains(type)) throw Error(root, $"there is no \"{type.Key()}\"");
                continue;
            }

            rulebook._sets[type] = Set(Object(root, type.Key()), type.Heads());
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
            if (_sets.TryGetValue(set, out var rows) && rows.ContainsKey(Indication.Restricting))
                return set;

        return null;
    }

    /// <summary>What each head shows, from the top.</summary>
    public HeadState[] Show(SignalType set, Indication indication) => _sets[set][indication];

    /// <summary>What a player should know about a rulebook that loads, or null.</summary>
    public string? Warning()
    {
        var without = SignalTypes.InUse.Where(type => SetFor(type, true) == null).Select(type => type.Key()).ToArray();
        return without.Length == 0
            ? null
            : $"There is no Restricting for {string.Join(", ", without)}, so those signals stay at stop instead.";
    }

    private static Dictionary<Indication, HeadState[]> Set(JObject set, int heads)
    {
        var names = Enum.GetNames(typeof(Indication));
        OnlyKeys(set, [..names, DESCRIPTION]);

        var rows = new Dictionary<Indication, HeadState[]>();
        foreach (Indication indication in Enum.GetValues(typeof(Indication)))
        {
            if (set[indication.ToString()] is not { } token)
            {
                if (indication == Indication.Restricting) continue;
                throw Error(set, $"there is no {indication}");
            }

            if (token is not JArray list || list.Count != heads)
                throw Error(token, $"expected a list in [ ] of {heads}, one for each head from the top");

            rows[indication] = list.Select(Head).ToArray();
        }

        return rows;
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
