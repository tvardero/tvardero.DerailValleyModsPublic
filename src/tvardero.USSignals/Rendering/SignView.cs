using tvardero.USSignals.Placement;
using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>The signs of the loaded world.</summary>
internal static class SignView
{
    private static readonly List<GameObject> Built = [];

    /// <summary>Takes down the signs built before.</summary>
    public static void Clear()
    {
        // Those of a world that is gone compare equal to null.
        foreach (var sign in Built)
            if (sign != null) UnityEngine.Object.Destroy(sign);
        Built.Clear();
    }

    /// <summary>Stands a sign next to a track, which carries it along when the game moves the world.</summary>
    public static GameObject Build(PlannedSign sign, Transform track, ModelLibrary models)
    {
        var root = new GameObject($"US {sign.Kind} {sign.Where}");
        Built.Add(root);
        root.transform.SetPositionAndRotation(ToVector(sign.Position), Quaternion.LookRotation(ToVector(sign.Facing)));
        root.transform.SetParent(track, true);

        var model = models.Spawn(sign.Kind == SignKind.YardLimit ? "Sign_YardLimit" : "Sign_EndOfTrack", root.transform);
        SignalVisual.AddLevelsOfDetail(root, model.Parts);
        return root;
    }

    private static Vector3 ToVector(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
}
