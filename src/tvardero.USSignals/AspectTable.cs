namespace tvardero.USSignals;

/// <summary>
/// The rulebook: what the two heads show for each indication. The top head is for the straight route, the bottom head for the
/// diverging one. This is the file to change for another rulebook.
/// </summary>
internal static class AspectTable
{
    private static readonly HeadState R = new(HeadColour.Red);
    private static readonly HeadState Y = new(HeadColour.Yellow);
    private static readonly HeadState G = new(HeadColour.Green);
    private static readonly HeadState FlashingRed = new(HeadColour.Red, true);

    public static (HeadState Top, HeadState Bottom) Heads(Indication indication) => indication switch
    {
        Indication.Clear => (G, R),
        Indication.Approach => (Y, R),
        Indication.DivergingClear => (R, G),
        Indication.DivergingApproach => (R, Y),
        Indication.Restricting => (R, FlashingRed),
        _ => (R, R),
    };
}
