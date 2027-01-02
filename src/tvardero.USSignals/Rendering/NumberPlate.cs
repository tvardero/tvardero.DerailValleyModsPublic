using tvardero.USSignals.DvSignals;
using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// The number plate of an intermediate signal: a white board with the station and direction above the number. The letters are
/// in the font of the signal's hover tooltip, taken from the game at run time. Without it they are built from a small dot font.
/// </summary>
internal static class NumberPlate
{
    private const float PIXEL = 0.012f;
    private const float THICKNESS = 0.008f;
    private const float FORWARD = 0.1f;
    private const float WIDEN = 1.5f;
    private const int COLUMNS = 5, ROWS = 7;

    private static UnityEngine.Object? _font;
    private static Type? _textType;
    private static bool _noFont;

    /// <summary>Each row of a letter as five bits, the left dot the highest.</summary>
    private static readonly Dictionary<char, byte[]> Font = new()
    {
        ['0'] = [14, 17, 19, 21, 25, 17, 14], ['1'] = [4, 12, 4, 4, 4, 4, 14], ['2'] = [14, 17, 1, 2, 4, 8, 31],
        ['3'] = [31, 2, 4, 2, 1, 17, 14], ['4'] = [2, 6, 10, 18, 31, 2, 2], ['5'] = [31, 16, 30, 1, 1, 17, 14],
        ['6'] = [6, 8, 16, 30, 17, 17, 14], ['7'] = [31, 1, 2, 4, 8, 8, 8], ['8'] = [14, 17, 17, 14, 17, 17, 14],
        ['9'] = [14, 17, 17, 15, 1, 2, 12], ['A'] = [14, 17, 17, 31, 17, 17, 17], ['B'] = [30, 17, 17, 30, 17, 17, 30],
        ['C'] = [14, 17, 16, 16, 16, 17, 14], ['D'] = [28, 18, 17, 17, 17, 18, 28], ['E'] = [31, 16, 16, 30, 16, 16, 31],
        ['F'] = [31, 16, 16, 30, 16, 16, 16], ['G'] = [14, 17, 16, 23, 17, 17, 15], ['H'] = [17, 17, 17, 31, 17, 17, 17],
        ['I'] = [14, 4, 4, 4, 4, 4, 14], ['J'] = [7, 2, 2, 2, 2, 18, 12], ['K'] = [17, 18, 20, 24, 20, 18, 17],
        ['L'] = [16, 16, 16, 16, 16, 16, 31], ['M'] = [17, 27, 21, 21, 17, 17, 17], ['N'] = [17, 17, 25, 21, 19, 17, 17],
        ['O'] = [14, 17, 17, 17, 17, 17, 14], ['P'] = [30, 17, 17, 30, 16, 16, 16], ['Q'] = [14, 17, 17, 17, 21, 18, 13],
        ['R'] = [30, 17, 17, 30, 20, 18, 17], ['S'] = [15, 16, 16, 14, 1, 1, 30], ['T'] = [31, 4, 4, 4, 4, 4, 4],
        ['U'] = [17, 17, 17, 17, 17, 17, 14], ['V'] = [17, 17, 17, 17, 17, 10, 4], ['W'] = [17, 17, 17, 21, 21, 21, 10],
        ['X'] = [17, 17, 10, 4, 10, 17, 17], ['Y'] = [17, 17, 17, 10, 4, 4, 4], ['Z'] = [31, 1, 2, 4, 8, 16, 31],
    };

    /// <summary>The parts of a plate whose back is at <paramref name="mount" />, facing +Z. A viewer's right is -X.</summary>
    public static IEnumerable<SpawnedPart> Build(Transform root, Vector3 mount, string origin, string number, ModelLibrary models)
    {
        var lines = new[] { origin, number };
        var width = (Math.Max(origin.Length, number.Length) * (COLUMNS + 1) + 1) * PIXEL * WIDEN;
        var height = (lines.Length * (ROWS + 2)) * PIXEL;

        // The mount is the middle of the mast.
        mount += Vector3.forward * FORWARD;
        yield return Box(root, mount, new Vector3(width, height, THICKNESS), "SignWhite", models);

        if (FindFont())
        {
            var row = height / lines.Length;
            var size = new Vector2(width - 2f * PIXEL, row - PIXEL);


            for (var line = 0; line < lines.Length; line++)
            {
                var at = new Vector3(0f, height / 2 - (line + 0.5f) * row, THICKNESS / 2 + 0.002f);
                yield return Text(root, mount + at, size, lines[line]);
            }

            yield break;
        }

        for (var line = 0; line < lines.Length; line++)
        {
            var text = lines[line];
            var left = (text.Length * (COLUMNS + 1) - 1) / 2f;
            var top = height / 2 / PIXEL - 1.5f - line * (ROWS + 2);

            for (var c = 0; c < text.Length; c++)
            {
                if (!Font.TryGetValue(char.ToUpperInvariant(text[c]), out var rows)) continue;

                for (var row = 0; row < ROWS; row++)
                for (var column = 0; column < COLUMNS; column++)
                {
                    if ((rows[row] & (1 << (COLUMNS - 1 - column))) == 0) continue;

                    var at = new Vector3((left - c * (COLUMNS + 1) - column) * PIXEL, (top - row) * PIXEL, THICKNESS / 2);
                    yield return Box(root, mount + at, new Vector3(PIXEL, PIXEL, 0.002f), "SignalBlack", models);
                }
            }
        }
    }

    /// <summary>Takes the font of the game's sign element, which DV Signals copies for its hover tooltip.</summary>
    private static bool FindFont()
    {
        if (_font != null) return true;
        if (_noFont) return false;

        try
        {
            var config = Reflect.GetStatic(Reflect.Find("DV.Signs.Sign"), "Config")!;
            var get = config.GetType().GetMethods(Reflect.INSTANCE)
                            .First(m => m.Name == "GetSignReference" && m.GetParameters() is [{ ParameterType.IsEnum: true }]);
            var sign = get.Invoke(config, [Enum.Parse(get.GetParameters()[0].ParameterType, "RectWhite")]);
            var element = (Component)sign.Get("uiDisplayElement")!;

            // The texts are TextMeshPro's, known by this property.
            var text = element.GetComponentsInChildren<Component>(true)
                              .First(c => c.GetType().GetProperty("enableAutoSizing") != null);
            _font = (UnityEngine.Object)text.Get("font")!;
            _textType = Reflect.Find("TMPro.TextMeshPro");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }

        _noFont = _font == null || _textType == null;
        return !_noFont;
    }

    /// <summary>One line of the plate, in a box of <paramref name="size" /> that it is scaled to fit.</summary>
    private static SpawnedPart Text(Transform root, Vector3 position, Vector2 size, string line)
    {
        var holder = new GameObject("NumberPlate");
        holder.transform.SetParent(root, false);
        var text = holder.AddComponent(_textType!);

        void Write(string property, object value) => _textType!.GetProperty(property)!.SetValue(text, value);
        void Choose(string property, string value) => Write(property, Enum.Parse(_textType!.GetProperty(property)!.PropertyType, value));

        Write("font", _font!);
        Write("text", line);
        Write("color", Color.black);
        Write("enableWordWrapping", false);
        Write("enableAutoSizing", true);
        Write("fontSizeMin", 0.1f);
        Write("fontSizeMax", 10f);
        Choose("alignment", "Center");

        var rect = (RectTransform)holder.transform;
        rect.sizeDelta = size;
        rect.localPosition = position;
        // Text reads from -Z, and the plate faces +Z.
        rect.localRotation = Quaternion.Euler(0f, 180f, 0f);
        FitText.Add(text, position, size);

        return new SpawnedPart(holder.name, "SignalBlack", -1, holder.GetComponent<MeshRenderer>());
    }

    private static SpawnedPart Box(Transform root, Vector3 position, Vector3 size, string material, ModelLibrary models)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = "NumberPlate";
        UnityEngine.Object.Destroy(box.GetComponent<Collider>());
        box.transform.SetParent(root, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        var renderer = box.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = models.GetMaterial(material);
        return new SpawnedPart(box.name, material, -1, renderer);
    }
}
