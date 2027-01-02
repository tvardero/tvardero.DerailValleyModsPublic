using Newtonsoft.Json.Linq;

namespace tvardero.USSignals;

/// <summary>The marker lamps of a B&amp;O signal: above (T) or below (B) the head, left, middle or right. O is none of them.</summary>
[Flags]
internal enum CplMarkers
{
    O = 0,
    TL = 1,
    TM = 2,
    TR = 4,
    BL = 8,
    BM = 16,
    BR = 32,
}

/// <summary>What a B&amp;O signal shows: the light of its main head and the marker lamps that are lit.</summary>
internal readonly record struct CplAspect(HeadState Light, CplMarkers Markers);

/// <summary>
/// The aspects of B&amp;O colour position signals. They have their own files, one for each signalling type, which are not
/// among the rulebooks to choose from: the signalType of the chosen rulebook decides which is used.
/// </summary>
internal sealed class CplRulebook
{
    private readonly Dictionary<string, CplAspect> _mast = [];
    private readonly Dictionary<string, CplAspect> _dwarf = [];
    private readonly Dictionary<string, CplAspect> _distant = [];
    private readonly Dictionary<string, CplAspect> _intermediate = [];

    private readonly Dictionary<string, string> _mastShownAs = [];
    private readonly Dictionary<string, string> _dwarfShownAs = [];
    private readonly Dictionary<string, string> _distantShownAs = [];
    private readonly Dictionary<string, string> _intermediateShownAs = [];

    /// <summary>Whether the file says what distant signals show. Without that, they are not drawn in this style.</summary>
    public bool HasDistant => _distant.Count > 0;

    public SignallingType Type { get; private set; }

    public static string FileName(SignallingType type) => $"BnOStyleHeads-{type}Signalling.json";

    /// <exception cref="Newtonsoft.Json.JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">The text is not a whole rulebook of the type.</exception>
    public static CplRulebook Parse(string text, SignallingType type)
    {
        var root = JObject.Parse(text);
        Rulebook.ReadName(root);
        var rulebook = new CplRulebook { Type = Rulebook.ReadType(root) };
        if (rulebook.Type != type) throw Rulebook.Error(root, $"this file is for the signalType \"{type.ToString().ToLowerInvariant()}\"");

        Rulebook.OnlyKeys(root, "name", "signalType", "controlPoint", "distant", "abs");
        var models = Rulebook.Object(root, "controlPoint");
        Rulebook.OnlyKeys(models, "mast", "dwarf");
        Read(Rulebook.Object(models, "mast"), rulebook._mast, rulebook._mastShownAs, Rulebook.RowNames(type));
        Read(Rulebook.Object(models, "dwarf"), rulebook._dwarf, rulebook._dwarfShownAs, Rulebook.RowNames(type));

        if (root["distant"] != null)
        {
            var distant = Rulebook.Object(root, "distant");
            Rulebook.OnlyKeys(distant, "mast");
            Read(Rulebook.Object(distant, "mast"), rulebook._distant, rulebook._distantShownAs, Rulebook.DistantRowNames(type));
        }

        if (root["abs"] != null)
        {
            var abs = Rulebook.Object(root, "abs");
            Rulebook.OnlyKeys(abs, "mast");
            Read(Rulebook.Object(abs, "mast"), rulebook._intermediate, rulebook._intermediateShownAs,
                Rulebook.IntermediateRowNames(type));
        }
        return rulebook;
    }

    public CplAspect Show(bool dwarf, Indication indication, SignalGroup group = SignalGroup.ControlPoint)
    {
        var rows = Rows(dwarf, indication, group, out var row, out _);
        return rows[row];
    }

    /// <summary>The name of the aspect shown for an indication, see <see cref="Rulebook.ShownName" />.</summary>
    public string ShownName(bool dwarf, Indication indication, SignalGroup group = SignalGroup.ControlPoint)
    {
        Rows(dwarf, indication, group, out var row, out var shownAs);
        return shownAs[row];
    }

    private Dictionary<string, CplAspect> Rows(bool dwarf, Indication indication, SignalGroup group, out string row,
                                               out Dictionary<string, string> shownAs)
    {
        var (rows, names) = group switch
        {
            SignalGroup.Distant => (_distant, _distantShownAs),
            // A file without its own has intermediate signals show what masts do.
            SignalGroup.Intermediate when _intermediate.Count > 0 => (_intermediate, _intermediateShownAs),
            _ => dwarf ? (_dwarf, _dwarfShownAs) : (_mast, _mastShownAs),
        };
        row = Rulebook.RowName(Type, indication, group == SignalGroup.Distant);
        if (!rows.ContainsKey(row))
            row = indication switch
            {
                Indication.StopAndProceed => nameof(Indication.Stop),
                Indication.AdvanceApproachDiverging => nameof(Indication.Clear),
                Indication.DivergingApproachRestricting => nameof(Indication.DivergingApproach),
                Indication.AdvanceApproachRestricting when group == SignalGroup.Intermediate
                                                           && rows.ContainsKey(nameof(Indication.AdvanceApproach)) =>
                    nameof(Indication.AdvanceApproach),
                Indication.AdvanceApproachRestricting => nameof(Indication.Clear),
                _ => nameof(Indication.Approach),
            };
        shownAs = names;
        return rows;
    }

    private static void Read(JObject set, Dictionary<string, CplAspect> rows, Dictionary<string, string> shownAs, string[] names)
    {
        Rulebook.OnlyKeys(set, names);

        foreach (var name in names)
            // These have an Approach or a Clear to fall back to.
            if (set[name] == null && name is not (nameof(Indication.AdvanceApproach) or nameof(Indication.ApproachDiverging)
                    or nameof(Indication.AdvanceApproachDiverging) or nameof(Indication.ApproachRestricting)
                    or nameof(Indication.DivergingApproachRestricting) or nameof(Indication.AdvanceApproachRestricting)
                    or "ApproachLimited" or "ApproachMedium" or "ApproachSlow") )
                throw Rulebook.Error(set, $"there is no {name}");

        foreach (var row in Rulebook.Rows(set, names, Aspect, shownAs)) rows.Add(row.Key, row.Value);
    }

    private static CplAspect Aspect(JToken token)
    {
        if (token is not JArray { Count: > 0 } list)
            throw Rulebook.Error(token, "expected a list in [ ] of the head's light and then the lit marker lamps");

        var markers = CplMarkers.O;
        foreach (var word in list.Skip(1)) markers |= Marker(word);
        return new CplAspect(Rulebook.Head(list[0]), markers);
    }

    private static CplMarkers Marker(JToken token)
    {
        var word = token.Type == JTokenType.String ? ((string)token!).ToUpperInvariant() : "";
        foreach (CplMarkers marker in Enum.GetValues(typeof(CplMarkers)))
            if (marker.ToString() == word)
                return marker;

        throw Rulebook.Error(token, "expected TL, TM, TR, BL, BM, BR or O");
    }
}
