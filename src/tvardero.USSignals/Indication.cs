namespace tvardero.USSignals;

/// <summary>What a signal tells the driver. Route signalling: it says which way the route goes, not how fast to run.</summary>
internal enum Indication
{
    Stop,
    Clear,
    Approach,
    DivergingClear,
    DivergingApproach,
    Restricting,
}

/// <summary>Colour of one head. Each style shows these in its own way.</summary>
internal enum HeadColour
{
    Red,
    Yellow,
    Green,
    Lunar,
}

internal readonly record struct HeadState(HeadColour Colour, bool Flashing = false);
