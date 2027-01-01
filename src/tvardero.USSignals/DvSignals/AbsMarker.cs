using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>Which intermediate signal a controller is: the line it is on and its place there.</summary>
internal sealed class AbsMarker : MonoBehaviour
{
    public int Line;
    public int Index;
}
