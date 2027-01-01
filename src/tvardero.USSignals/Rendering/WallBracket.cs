using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// The bracket a signal on a tunnel wall stands on: a post behind it with two arms bolted to the rock, a knee brace, the shelf
/// the signal stands on, straps around its case, and for a plate a pipe below. Everything is in the signal's space, in which
/// +X is towards the track and +Z towards the driver. The pieces are made by tools/models/build.py.
/// </summary>
internal sealed class WallBracket
{
    /// <summary>How far below a signal its plate hangs.</summary>
    public const float PLATE_DROP = 0.35f;

    private const float HALF_BEAM = 0.05f;
    private const float SHELF = 0.022f;
    private const float POST_BEHIND = 0.07f; // from the backmost part of the signal to the middle of the post
    private const float INTO_ROCK = 0.15f;

    private readonly Transform _root;
    private readonly ModelLibrary _models;
    private readonly List<SpawnedPart> _parts = [];

    private WallBracket(Transform root, ModelLibrary models) => (_root, _models) = (root, models);

    /// <param name="signal">The box around the signal.</param>
    /// <param name="back">Where the back of its case is.</param>
    /// <param name="straps">The heights of the straps around the case. Without any, it gets one or two by its height.</param>
    /// <param name="rock">How far the wall is from a point, towards -X.</param>
    /// <param name="plate">Whether a plate hangs below.</param>
    /// <param name="board">Whether that plate is a number plate, which needs a clamp of its own.</param>
    public static IReadOnlyList<SpawnedPart> Build(Transform root, ModelLibrary models, Bounds signal, float back,
                                                   float[] straps, Func<Vector3, float> rock, bool plate, bool board)
    {
        var bracket = new WallBracket(root, models);
        var post = signal.min.z - POST_BEHIND;
        var foot = signal.min.y;
        var lower = foot - SHELF - HALF_BEAM;
        // The post reaches the highest strap.
        var upper = straps.Length > 0 ? straps.Max() : foot + signal.size.y * 0.75f;

        // The post, and the two arms to the wall with their corner plates.
        bracket.Beam(new Vector3(0f, lower - HALF_BEAM, post), new Vector3(0f, upper + HALF_BEAM, post));
        bracket.Arm(lower, post, rock, false);
        bracket.Arm(upper, post, rock, true);

        // A knee brace under the lower arm, to the wall further down.
        var below = new Vector3(0f, lower - 0.45f, post);
        var end = new Vector3(-rock(below), below.y, post);
        bracket.Beam(new Vector3(end.x * 0.45f, lower - HALF_BEAM, post), end + Vector3.left * INTO_ROCK);
        bracket.Spawn("Wall_Plate", end);

        var shelf = bracket.Spawn("Wall_Shelf", new Vector3(0f, foot, post - HALF_BEAM));
        shelf.localScale = new Vector3(1f, 1f, signal.center.z + 0.06f - post + HALF_BEAM);
        foreach (var x in new[] { -0.15f, 0.15f })
            bracket.Spawn("Wall_Bolt", new Vector3(x, foot, signal.center.z));

        // Straps across the back of the case, each on a stud through from the post.
        if (straps.Length == 0)
            straps = (signal.size.y > 0.8f ? new[] { 0.35f, 0.75f } : [0.75f]).Select(at => foot + signal.size.y * at).ToArray();
        foreach (var y in straps)
        {
            bracket.Beam(new Vector3(0f, y, post), new Vector3(0f, y, 0f));
            bracket.Spawn("Wall_Strap", new Vector3(0f, y, back));
        }

        if (plate)
        {
            var low = foot - PLATE_DROP - 0.12f;
            var pipe = bracket.Spawn("Wall_Pipe", new Vector3(0f, low, 0f));
            pipe.localScale = new Vector3(1f, foot - low, 1f);
            if (board) bracket.Spawn("Wall_PlateClamp", new Vector3(0f, foot - PLATE_DROP, 0f));
        }

        return bracket._parts;
    }

    private void Arm(float height, float post, Func<Vector3, float> rock, bool gussetBelow)
    {
        var wall = -rock(new Vector3(0f, height, post));
        // A little past the post on the track side, and well into the rock.
        Beam(new Vector3(HALF_BEAM + 0.04f, height, post), new Vector3(wall - INTO_ROCK, height, post));
        Spawn("Wall_Plate", new Vector3(wall, height, post));

        // In the corner at the post, on the inner side of the frame.
        var side = gussetBelow ? 1f : -1f;
        var corner = Spawn("Wall_Gusset", new Vector3(-HALF_BEAM, height - side * HALF_BEAM, post));
        corner.localScale = new Vector3(1f, side, 1f);
    }

    /// <summary>A beam from one point to another.</summary>
    private void Beam(Vector3 from, Vector3 to)
    {
        var beam = Spawn("Wall_Beam", from);
        beam.localRotation = Quaternion.FromToRotation(Vector3.left, to - from);
        beam.localScale = new Vector3((to - from).magnitude, 1f, 1f);
    }

    private Transform Spawn(string name, Vector3 position)
    {
        var model = _models.Spawn(name, _root, position);
        _parts.AddRange(model.Parts);
        return model.Root.transform;
    }
}
