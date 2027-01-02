using UnityEngine;

namespace tvardero.USSignals.Rendering;

internal static class LampColours
{
    public static readonly Color Green = new(0f, 1f, 0.68f);
    public static readonly Color Yellow = new(1f, 0.67f, 0f);
    public static readonly Color Red = new(1f, 0.2f, 0.16f);
    public static readonly Color Lunar = new(0.75f, 0.88f, 1f);

    public static Color Of(HeadColour colour) => colour switch
    {
        HeadColour.Green => Green,
        HeadColour.Yellow => Yellow,
        HeadColour.Lunar or HeadColour.Dot => Lunar,
        _ => Red,
    };
}
