namespace tvardero.USSignals;

/// <summary>Values settled by testing in game.</summary>
internal static class Tuning
{
    public const float LENS_BRIGHTNESS = 0.8f;
    public const float GLARE_SIZE = 1.2f;
    public const float GLARE_FALLOFF = 7.5f;
    public const float LAMP_STRENGTH = 0.015f;
    public const float HOOD_REFLECTION = 1f;
    public const float HOOD_DISTANCE = 30f;

    /// <summary>Farther than this, lamps do not light their surroundings.</summary>
    public const float SPOTLIGHT_DISTANCE = 150f;

    /// <summary>The paint is nearly black, so the hood light needs this much more to show the same reflection.</summary>
    public const float HOOD_PAINT_COMPENSATION = 3f;
}
