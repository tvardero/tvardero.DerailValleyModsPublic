using UnityEngine;

namespace tvardero.USSignals.Hud;

/// <summary>
/// The hover images, drawn ahead of time by tools/icons/render.py. Multi-chamber and searchlight signals share theirs: at that
/// size both are a coloured circle per head.
/// </summary>
internal static class HudIcons
{
    private static readonly Dictionary<string, Sprite> Sprites = [];

    private static string _folder = "";

    public static void Setup(string modPath) => _folder = Path.Combine(modPath, "Icons");

    /// <param name="markers">Which marker lamps a B&O signal has.</param>
    /// <param name="heads">What each head of the signal shows, from the top.</param>
    public static Sprite Get(HeadStyle style, bool dwarf, Indication indication, string markers, params HeadState[] heads)
    {
        // B&O draws a diverging next signal as approach.
        if (style == HeadStyle.ColourPosition)
            indication = indication switch
            {
                Indication.ApproachDiverging => Indication.Approach,
                Indication.DivergingApproachDiverging => Indication.DivergingApproach,
                _ => indication,
            };

        var name = style == HeadStyle.ColourPosition
            ? $"cpl_{(dwarf ? "dwarf" : "mast")}{markers}_{indication}"
            : $"{(style == HeadStyle.Semaphore ? "semaphore" : "lights")}_{(dwarf ? "dwarf" : "mast")}_"
              + string.Join("_", heads.Select(Code));

        if (Sprites.TryGetValue(name, out var sprite) && sprite != null) return sprite;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(Path.Combine(_folder, name + ".png")));
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;

        // DV Signals sizes the image by its pixels, and names its HUD element after the sprite.
        sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        sprite.name = "US " + name;
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Sprites[name] = sprite;
        return sprite;
    }

    private static string Code(HeadState head)
    {
        var letter = head.Colour switch
        {
            HeadColour.Green => "G",
            HeadColour.Yellow => "Y",
            HeadColour.Lunar => "L",
            HeadColour.Off => "O",
            _ => "R",
        };
        return head.Flashing ? "F" + letter : letter;
    }
}
