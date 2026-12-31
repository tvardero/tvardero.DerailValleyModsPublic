using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace tvardero.USSignals;

/// <summary>
/// What the heads of a signal show for each indication, with a set for each <see cref="SignalType" />, read from a JSON file. The
/// README describes it. B&amp;O signals have their own aspects and do not use it.
/// </summary>
internal sealed class Rulebook
{
    private const string WHEN_RESTRICTING_IS = "whenRestrictingIs";
    private const string DESCRIPTION = "description";
    private const string RESTRICTING = "restricting";

    // By the names of the options in the file, in the order of RestrictingAspect.
    private static readonly string[] RestrictingKeys = ["lunar", "flashingRed", "flashingYellow", "solidYellow"];

    // Per type, then per restricting option. A row has a head for each of the signal's, from the top; null is the restricting
    // aspect selected in the options.
    private readonly Dictionary<SignalType, Dictionary<Indication, HeadState?[]>[]> _sets = [];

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

    /// <summary>What each head shows, from the top.</summary>
    public HeadState[] Show(SignalType type, Indication indication, RestrictingAspect restricting)
    {
        var selected = Selected(restricting);
        return _sets[type][(int)restricting][indication].Select(head => head ?? selected).ToArray();
    }

    private static HeadState Selected(RestrictingAspect aspect) => aspect switch
    {
        RestrictingAspect.FlashingRed => new HeadState(HeadColour.Red, true),
        RestrictingAspect.FlashingYellow => new HeadState(HeadColour.Yellow, true),
        RestrictingAspect.Yellow => new HeadState(HeadColour.Yellow),
        _ => new HeadState(HeadColour.Lunar),
    };

    /// <summary>The rows of one signal type, for each restricting option.</summary>
    private static Dictionary<Indication, HeadState?[]>[] Set(JObject set, int heads)
    {
        var names = Enum.GetNames(typeof(Indication));
        OnlyKeys(set, [..names, WHEN_RESTRICTING_IS, DESCRIPTION]);

        var general = Rows(set, heads);
        foreach (var name in names)
            if (set[name] == null)
                throw Error(set, $"there is no {name}");

        var variants = set[WHEN_RESTRICTING_IS] == null ? null : Object(set, WHEN_RESTRICTING_IS);
        if (variants != null) OnlyKeys(variants, RestrictingKeys);

        return RestrictingKeys.Select(key =>
                              {
                                  var rows = new Dictionary<Indication, HeadState?[]>(general);
                                  if (variants?[key] == null) return rows;

                                  var variant = Object(variants, key);
                                  OnlyKeys(variant, names);
                                  foreach (var row in Rows(variant, heads)) rows[row.Key] = row.Value;
                                  return rows;
                              })
                              .ToArray();
    }

    private static Dictionary<Indication, HeadState?[]> Rows(JObject parent, int heads)
    {
        var rows = new Dictionary<Indication, HeadState?[]>();
        foreach (Indication indication in Enum.GetValues(typeof(Indication)))
        {
            if (parent[indication.ToString()] is not { } token) continue;
            if (token is not JArray list || list.Count != heads)
                throw Error(token, $"expected a list in [ ] of {heads}, one for each head from the top");

            rows[indication] = list.Select(Head).ToArray();
        }

        return rows;
    }

    private static HeadState? Head(JToken token)
    {
        var word = token.Type == JTokenType.String ? (string)token! : "";
        if (word.Equals(RESTRICTING, StringComparison.OrdinalIgnoreCase)) return null;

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
            _ => throw Error(token, "expected R, Y, G, L, O, FR, FY, FG, FL or restricting"),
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
