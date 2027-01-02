using tvardero.USSignals.DvSignals;
using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// Shrinks a TextMeshPro line and centres it in its box by the letters it actually drew. Auto sizing goes by the metrics of the
/// font, and the game's sign font draws well outside them. Works once, then removes itself.
/// </summary>
internal sealed class FitText : MonoBehaviour
{
    private Component _text = null!;
    private Vector3 _centre;
    private Vector2 _size;

    public static void Add(Component text, Vector3 centre, Vector2 size)
    {
        var fit = text.gameObject.AddComponent<FitText>();
        fit._text = text;
        fit._centre = centre;
        fit._size = size;
    }

    private void LateUpdate()
    {
        var update = _text.GetType().GetMethods(Reflect.INSTANCE).First(m => m.Name == "ForceMeshUpdate");
        update.Invoke(_text, update.GetParameters().Select(p => (object)false).ToArray());

        // The mesh keeps unused vertices at the origin.
        var vertices = ((Mesh)_text.Get("mesh")!).vertices.Where(v => v != Vector3.zero).ToArray();
        if (vertices.Length == 0) return;

        var drawn = new Bounds(vertices[0], Vector3.zero);
        foreach (var vertex in vertices) drawn.Encapsulate(vertex);

        var scale = Math.Min(1f, Math.Min(_size.x / drawn.size.x, _size.y / drawn.size.y));
        transform.localScale = Vector3.one * scale;
        transform.localPosition = _centre - transform.localRotation * (drawn.center * scale);
        Destroy(this);
    }
}
