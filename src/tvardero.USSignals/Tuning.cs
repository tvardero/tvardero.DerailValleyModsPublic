namespace tvardero.USSignals;

/// <summary>Values settled by testing in game.</summary>
internal static class Tuning
{
    public const float DISTANCE_FROM_WEST_END = 40f;
    public const float MAST_RIGHT_OFFSET = 2f;
    public const float DWARF_AHEAD = 8f;
    public const float DWARF_RIGHT_OFFSET = 2f;

    public const float LENS_BRIGHTNESS = 0.9f;
    public const float GLARE_SIZE = 1.2f;
    public const float GLARE_FALLOFF = 7.5f;
    public const float LAMP_STRENGTH = 0.015f;
    public const float HOOD_REFLECTION = 1f;
    public const float HOOD_DISTANCE = 30f;

    /// <summary>The paint is nearly black, so the hood light needs this much more to show the same reflection.</summary>
    public const float HOOD_PAINT_COMPENSATION = 3f;
}
