namespace tvardero.USSignals;

/// <summary>Aspects the test signal can be switched to by hand. Speeds in km/h.</summary>
public enum Aspect
{
    Stop,
    Clear,
    Approach,
    Limited,
    Medium,
    Slow,
    Dark,
}

/// <summary>Index of a lamp in a three chamber head, from the top.</summary>
public enum Lamp
{
    Green,
    Yellow,
    Red,
    None,
}

public readonly record struct HeadState(Lamp Lamp, bool Flashing = false);

public static class AspectExtensions
{
    private static readonly HeadState G = new(Lamp.Green);
    private static readonly HeadState Y = new(Lamp.Yellow);
    private static readonly HeadState R = new(Lamp.Red);
    private static readonly HeadState Off = new(Lamp.None);

    /// <summary>State of the top, middle and bottom head.</summary>
    public static HeadState[] Heads(this Aspect aspect) => aspect switch
    {
        Aspect.Stop => [R, R, R],
        Aspect.Clear => [G, R, R],
        Aspect.Approach => [Y, R, R],
        Aspect.Limited => [R, new HeadState(Lamp.Green, true), R],
        Aspect.Medium => [R, G, R],
        Aspect.Slow => [R, R, G],
        _ => [Off, Off, Off],
    };
}
