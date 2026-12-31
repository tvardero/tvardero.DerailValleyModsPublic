using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace tvardero.USSignals;

/// <summary>
/// What the heads show for each indication, read from a JSON file. The top head is for the straight route, the bottom head for
/// the diverging one. The README describes the format. B&amp;O signals have their own aspects and do not use it.
/// </summary>
internal sealed class Rulebook
{
    private const string ASPECTS = "aspects";
    private const string SOLID_YELLOW = "solidYellowRestricting";
    private const string DESCRIPTION = "description";
    private const string TOP = "top";
    private const string BOTTOM = "bottom";
    private const string RESTRICTING = "restricting";

    // A null head is the restricting aspect selected in the options.
    private readonly Dictionary<Indication, (HeadState? Top, HeadState? Bottom)> _rows = [];
    private readonly Dictionary<Indication, (HeadState? Top, HeadState? Bottom)> _solidYellowRows = [];

    /// <exception cref="Newtonsoft.Json.JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var root = JObject.Parse(text);
        OnlyKeys(root, ASPECTS, SOLID_YELLOW, DESCRIPTION);

        var rulebook = new Rulebook();
        Rows(Object(root, ASPECTS), rulebook._rows);
        if (root[SOLID_YELLOW] != null) Rows(Object(root, SOLID_YELLOW), rulebook._solidYellowRows);

        foreach (Indication indication in Enum.GetValues(typeof(Indication)))
            if (!rulebook._rows.ContainsKey(indication))
                throw Error(root[ASPECTS]!, $"there is no {indication}");

        return rulebook;
    }

    private static void Rows(JObject section, Dictionary<Indication, (HeadState? Top, HeadState? Bottom)> rows)
    {
        var names = Enum.GetNames(typeof(Indication));
        OnlyKeys(section, names);

        foreach (var name in names)
        {
            if (section[name] == null) continue;
            var row = Object(section, name);
            OnlyKeys(row, TOP, BOTTOM);
            var top = Head(row, TOP);
            if (top is null or { Colour: HeadColour.Lunar }) throw Error(row[TOP]!, "only the bottom head can show lunar or restricting");
            rows[(Indication)Enum.Parse(typeof(Indication), name)] = (top, Head(row, BOTTOM));
        }
    }

    private static HeadState? Head(JObject row, string key)
    {
        var token = row[key] ?? throw Error(row, $"there is no \"{key}\"");
        var word = token.Type == JTokenType.String ? (string)token! : "";
        if (word.Equals(RESTRICTING, StringComparison.OrdinalIgnoreCase)) return null;

        var code = word.ToUpperInvariant();
        return code switch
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

    /// <param name="singleHead">A mast with one head, which is then also its bottom head.</param>
    public (HeadState Top, HeadState Bottom) Heads(Indication indication, RestrictingAspect restricting, bool singleHead)
    {
        if (restricting != RestrictingAspect.Yellow || !_solidYellowRows.TryGetValue(indication, out var row)) row = _rows[indication];

        var selected = Selected(restricting);
        var (top, bottom) = (row.Top ?? selected, row.Bottom ?? selected);
        return (singleHead && indication == Indication.Restricting ? bottom : top, bottom);
    }

    private static HeadState Selected(RestrictingAspect aspect) => aspect switch
    {
        RestrictingAspect.FlashingRed => new HeadState(HeadColour.Red, true),
        RestrictingAspect.FlashingYellow => new HeadState(HeadColour.Yellow, true),
        RestrictingAspect.Yellow => new HeadState(HeadColour.Yellow),
        _ => new HeadState(HeadColour.Lunar),
    };
}
