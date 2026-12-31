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

    /// <param name="singleHead">A mast with one head, which is then also its bottom head.</param>
    public static (HeadState Top, HeadState Bottom) Heads(Indication indication, RestrictingAspect restricting, bool singleHead)
    {
        // Solid yellow for restricting would look like a slow aspect, so then the slow aspects flash instead.
        var flashSlow = restricting == RestrictingAspect.Yellow;
        var slowGreen = new HeadState(HeadColour.Green, flashSlow);
        var slowYellow = new HeadState(HeadColour.Yellow, flashSlow);

        return indication switch
        {
            Indication.Clear => (G, R),
            // On one head, approach is the yellow that restricting would be mistaken for. Clear stays solid: flashing green
            // there would read as advance approach.
            Indication.Approach => (singleHead ? slowYellow : Y, R),
            Indication.DivergingClear => (R, slowGreen),
            Indication.DivergingApproach => (R, slowYellow),
            Indication.Restricting => (singleHead ? Restricting(restricting) : R, Restricting(restricting)),
            _ => (R, R),
        };
    }

    private static HeadState Restricting(RestrictingAspect aspect) => aspect switch
    {
        RestrictingAspect.FlashingRed => new HeadState(HeadColour.Red, true),
        RestrictingAspect.FlashingYellow => new HeadState(HeadColour.Yellow, true),
        RestrictingAspect.Yellow => Y,
        _ => new HeadState(HeadColour.Lunar),
    };
}
