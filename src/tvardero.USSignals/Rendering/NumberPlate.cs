using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// The number plate of an intermediate signal: a white board with the station and direction above the number. The letters are
/// built from a small dot font, as a text component would need a font and shader the game may not give.
/// </summary>
internal static class NumberPlate
{
    private const float PIXEL = 0.012f;
    private const float THICKNESS = 0.008f;
    private const float FORWARD = 0.1f;
    private const int COLUMNS = 5, ROWS = 7;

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
        var width = (Math.Max(origin.Length, number.Length) * (COLUMNS + 1) + 1) * PIXEL;
        var height = (lines.Length * (ROWS + 2)) * PIXEL;

        // The mount is the middle of the mast.
        mount += Vector3.forward * FORWARD;
        yield return Box(root, mount, new Vector3(width, height, THICKNESS), "SignWhite", models);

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
