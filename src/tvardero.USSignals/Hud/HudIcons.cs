using UnityEngine;

namespace tvardero.USSignals.Hud;

/// <summary>
/// The hover images, put together from layers drawn ahead of time by tools/icons/render.py: the signal as built and one picture
/// for each thing on it. Multi-chamber and searchlight signals share theirs: at that size both are a coloured circle per head.
/// </summary>
internal static class HudIcons
{
    /// <summary>What the names of the mod's images start with, and so those of the HUD elements showing them.</summary>
    public const string PREFIX = "US ";

    private static readonly Dictionary<string, Sprite> Sprites = [];

    private static string _folder = "";

    public static void Setup(string modPath) => _folder = Path.Combine(modPath, "Icons");

    /// <param name="plain">Which heads, from the top, are a red lamp without an arm.</param>
    /// <param name="heads">What each head of the signal shows, from the top.</param>
    public static Sprite Semaphore(bool dwarf, bool distant, bool[] plain, HeadState[] heads)
    {
        var kind = dwarf ? "dwarf" : "mast";
        // All arms first, so that none lies over a lamp. A flashing head has the arm of a steady one.
        var arms = heads.Select((head, i) => (head, i))
                        .Where(h => !plain[h.i])
                        .Select(h => $"semaphore_{kind}_{(distant ? "distant" : "arm")}_{h.i}_{Code(h.head with { Flashing = false })}");
        var lamps = heads.Select((head, i) => $"semaphore_{kind}_lamp_{i}_{Code(head)}");
        return Layered($"semaphore_{kind}_base_{heads.Length}", arms.Concat(lamps).ToList());
    }

    /// <param name="heads">What each head of the signal shows, from the top.</param>
    public static Sprite Get(bool dwarf, params HeadState[] heads)
    {
        var kind = dwarf ? "dwarf" : "mast";
        // A dark light is part of the signal as built.
        var shown = heads.Select((head, i) => (head, name: $"lights_{kind}_{i}_{Code(head)}"))
                         .Where(h => h.head.Colour != HeadColour.Off)
                         .Select(h => h.name)
                         .ToList();
        return Layered($"lights_{kind}_base_{heads.Length}", shown);
    }

    /// <summary>
    /// B&amp;O pictures are put together from the signal as built and one picture for each thing that is lit, so that any
    /// aspect of a B&amp;O rulebook can be drawn.
    /// </summary>
    /// <param name="top">The marker lamps the signal has above its head, of L, M and R.</param>
    /// <param name="bottom">The same below.</param>
    public static Sprite ColourPosition(bool dwarf, string top, string bottom, CplAspect aspect)
    {
        var kind = dwarf ? "cpl_dwarf" : "cpl_mast";
        var lit = new List<string>();
        // A flashing light is drawn lit, without the rays of the other styles.
        if (aspect.Light.Colour != HeadColour.Off) lit.Add($"{kind}_pair_{Code(aspect.Light with { Flashing = false })}");
        foreach (CplMarkers marker in Enum.GetValues(typeof(CplMarkers)))
            if (marker != CplMarkers.O && (aspect.Markers & marker) != 0)
                lit.Add($"{kind}_lamp_{marker}");

        var built = $"{kind}_base_{(top.Length > 0 ? top : "0")}_{(bottom.Length > 0 ? bottom : "0")}";
        return Layered(built, lit);
    }

    /// <summary>PRR pictures are the signal dark and one picture for each of its heads.</summary>
    /// <param name="dotBelow">Whether the lowest mast head is just a lamp for the dot.</param>
    public static Sprite PositionLight(bool dwarf, bool coloured, bool dotBelow, HeadState[] heads)
    {
        // The one head dwarf is shaped unlike the two head one, and three heads need a taller picture.
        var kind = dwarf ? heads.Length == 1 ? "prr_pot" : "prr_dwarf" : heads.Length == 3 ? "prr_mast3" : "prr_mast";
        var form = coloured ? "colour" : "position";
        // A flashing head is drawn lit, with rays. A lower head does not show red.
        var lit = heads.Select((head, i) => $"{kind}_{form}_{(i == 0 ? "top" : i == heads.Length - 1 ? "bottom" : "middle")}_{Code(head)}")
                       .Where((name, i) => heads[i].Colour != HeadColour.Off && (i == 0 || heads[i].Colour != HeadColour.Red));
        return Layered($"{kind}_base_{heads.Length}{(dotBelow ? "_dot" : "")}", lit.ToList());
    }

    /// <summary>The picture of a distant: the same signal with the D plate.</summary>
    public static Sprite WithDistantPlate(Sprite image) => WithPlate(image, "plate_d");

    /// <summary>The picture of an intermediate signal: the same signal with its number plate, left blank.</summary>
    public static Sprite WithNumberPlate(Sprite image) => WithPlate(image, "plate_number");

    /// <summary>
    /// The picture with a plate on its mast, right below the lowest head. Where the foot leaves no room for the plate there, the
    /// picture is made taller by a piece of post.
    /// </summary>
    private static Sprite WithPlate(Sprite image, string layer)
    {
        // Rows are counted from the bottom: the ground line ends below CUT, and the lowest row of the plate's picture may not be
        // under LOWEST.
        const int cut = 19;
        const int lowest = 15;

        var name = image.name.Substring(PREFIX.Length) + "+" + layer;
        if (Sprites.TryGetValue(name, out var sprite) && sprite != null) return sprite;

        var width = image.texture.width;
        var height = image.texture.height;
        var pixels = image.texture.GetPixels32();
        var opaque = Enumerable.Range(0, height)
                               .Select(row => Enumerable.Range(0, width).Count(x => pixels[row * width + x].a > 128))
                               .ToArray();

        // A head is much wider than the post. Its round lower edge goes on down for as long as it is wider than the post.
        var head = cut + 2;
        while (head < height - 1 && opaque[head] <= 28) head++;
        while (head > cut + 2 && opaque[head - 1] > 20) head--;

        // The plate is as wide as the pictures. Its top row is empty, and may lie over the head.
        var plate = Load(layer);
        var plateRows = plate.height - 1;
        var lift = Math.Max(0, lowest + plateRows - head);
        // The piece of post to add is the barest row of it, dark in its middle.
        var post = Enumerable.Range(cut + 2, height - cut - 2)
                             .Where(row => pixels[row * width + width / 2] is { a: > 128, r: < 60 } && opaque[row] >= 12)
                             .OrderBy(row => Enumerable.Range(0, width).Sum(x => pixels[row * width + x].a))
                             .First();
        var taller = new Color32[width * (height + lift)];
        Array.Copy(pixels, 0, taller, 0, width * cut);
        for (var row = 0; row < lift; row++) Array.Copy(pixels, width * post, taller, width * (cut + row), width);
        Array.Copy(pixels, width * cut, taller, width * (cut + lift), width * (height - cut));

        var texture = new Texture2D(width, height + lift, TextureFormat.RGBA32, false);
        texture.SetPixels32(taller);
        Draw(texture, plate, head + lift - plateRows);
        UnityEngine.Object.Destroy(plate);
        texture.Apply();
        return Make(name, texture);
    }

    /// <summary>Draws one picture over a part of another of the same width, without applying it.</summary>
    private static void Draw(Texture2D onto, Texture2D layer, int row)
    {
        var pixels = onto.GetPixels32();
        var above = layer.GetPixels32();
        for (var i = 0; i < above.Length; i++)
        {
            var at = row * onto.width + i;
            var under = pixels[at];
            var alpha = above[i].a / 255f;
            var blended = Color32.Lerp(under, above[i], alpha);
            blended.a = (byte)Math.Max(under.a, above[i].a);
            pixels[at] = blended;
        }

        onto.SetPixels32(pixels);
    }

    private static Sprite Layered(string built, List<string> lit)
    {
        var name = string.Join("+", lit.Prepend(built));
        if (Sprites.TryGetValue(name, out var sprite) && sprite != null) return sprite;

        var texture = Load(built);
        var pixels = texture.GetPixels32();
        foreach (var layer in lit)
        {
            var over = Load(layer);
            var above = over.GetPixels32();
            // The top edges are in line, and rows are counted from the bottom. What sticks out below is empty.
            var shift = (texture.height - over.height) * texture.width;
            for (var i = Math.Max(0, -shift); i < above.Length; i++)
                pixels[i + shift] = Color32.Lerp(pixels[i + shift], new Color32(above[i].r, above[i].g, above[i].b, 255),
                                                 above[i].a / 255f);
            UnityEngine.Object.Destroy(over);
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Make(name, texture);
    }

    private static Texture2D Load(string name)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(Path.Combine(_folder, name + ".png")));
        return texture;
    }

    private static Sprite Make(string name, Texture2D texture)
    {
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;

        // DV Signals sizes the image by its pixels, and names its HUD element after the sprite.
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        sprite.name = PREFIX + name;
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
            HeadColour.Dot => "D",
            _ => "R",
        };
        return head.Flashing ? "F" + letter : letter;
    }
}
