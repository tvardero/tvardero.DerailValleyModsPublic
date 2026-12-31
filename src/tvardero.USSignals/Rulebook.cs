namespace tvardero.USSignals;

/// <summary>
/// What the heads show for each indication, read from a text file. The top head is for the straight route, the bottom head for
/// the diverging one. Assets/Rulebooks/test.txt describes the format. B&amp;O signals have their own aspects and do not use it.
/// </summary>
internal sealed class Rulebook
{
    private const string SOLID_YELLOW_SECTION = "[solid yellow restricting]";
    private const string RESTRICTING = "restricting";

    // A null head is the restricting aspect selected in the options.
    private readonly Dictionary<Indication, (HeadState? Top, HeadState? Bottom)> _rows = [];
    private readonly Dictionary<Indication, (HeadState? Top, HeadState? Bottom)> _solidYellowRows = [];

    /// <exception cref="FormatException">The text is not a whole rulebook.</exception>
    public static Rulebook Parse(string text)
    {
        var rulebook = new Rulebook();
        var rows = rulebook._rows;
        var number = 0;

        foreach (var raw in text.Split('\n'))
        {
            number++;
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0) continue;

            if (line.Equals(SOLID_YELLOW_SECTION, StringComparison.OrdinalIgnoreCase))
            {
                rows = rulebook._solidYellowRows;
                continue;
            }

            var words = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (words.Length != 3) throw Error("expected an indication, the top head and the bottom head");
            if (!Enum.TryParse(words[0], true, out Indication indication) || !Enum.IsDefined(typeof(Indication), indication))
                throw Error($"unknown indication '{words[0]}'");

            var top = Head(words[1]);
            if (top is null or { Colour: HeadColour.Lunar }) throw Error("only the bottom head can show lunar or restricting");
            rows[indication] = (top, Head(words[2]));
        }

        foreach (Indication indication in Enum.GetValues(typeof(Indication)))
            if (!rulebook._rows.ContainsKey(indication))
                throw new FormatException($"There is no row for {indication}.");

        return rulebook;

        FormatException Error(string problem) => new($"Line {number}: {problem}.");

        HeadState? Head(string word)
        {
            var code = word.ToUpperInvariant();
            if (code == RESTRICTING.ToUpperInvariant()) return null;

            var flashing = code.Length == 2 && code[0] == 'F';
            if (flashing) code = code.Substring(1);
            HeadColour colour = code switch
            {
                "R" => HeadColour.Red,
                "Y" => HeadColour.Yellow,
                "G" => HeadColour.Green,
                "L" => HeadColour.Lunar,
                _ => throw Error($"unknown head aspect '{word}'"),
            };
            return new HeadState(colour, flashing);
        }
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
