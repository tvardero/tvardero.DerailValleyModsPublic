using System.Collections;
using System.Reflection;
using HarmonyLib;
using tvardero.USSignals.Placement;
using tvardero.USSignals.Rendering;
using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// DV Signals calls a route diverging if it runs over a switch track that is not named exactly "[track through]". The Double
/// Track mod's numbered names fail that, so straight routes show as diverging. This replaces the test for our own signals.
/// </summary>
internal sealed class DivergingRoutes(string id)
{
    private static readonly Dictionary<object, bool> Diverging = [];
    private static PropertyInfo _definition = null!;
    private static PropertyInfo _block = null!;
    private static PropertyInfo? _tracks;
    private static FieldInfo? _track;

    private readonly Harmony _harmony = new(id);

    public void Install()
    {
        var aspect = Reflect.Find("Signals.Game.Aspects.JunctionPathAspect");
        _definition = aspect.GetProperty("Definition", Reflect.INSTANCE)!;
        _block = aspect.GetProperty("Block", Reflect.INSTANCE)!;
        _harmony.Patch(aspect.GetMethod("MeetsConditions", Reflect.INSTANCE),
            prefix: new HarmonyMethod(typeof(DivergingRoutes), nameof(MeetsConditions)));
    }

    public void Uninstall()
    {
        _harmony.UnpatchAll(_harmony.Id);
        Diverging.Clear();
    }

    /// <returns>Whether DV Signals' own method should still run.</returns>
    private static bool MeetsConditions(object __instance, ref bool __result)
    {
        var definition = (Component)_definition.GetValue(__instance);
        if (definition.GetComponentInParent<SignalVisual>() == null) return true; // another pack's signal

        var block = _block.GetValue(__instance);
        __result = false;
        if (block == null) return false;

        _tracks ??= block.GetType().GetProperty("Tracks", Reflect.INSTANCE)!;
        foreach (var info in (IEnumerable)_tracks.GetValue(block))
        {
            _track ??= info.GetType().GetField("Track", Reflect.INSTANCE)!;
            if (!IsDiverging((Component)_track.GetValue(info))) continue;
            __result = true;
            break;
        }

        return false;
    }

    private static bool IsDiverging(Component track)
    {
        if (!Diverging.TryGetValue(track, out var diverging))
            Diverging[track] = diverging = (bool)track.Get("isJunctionTrack")! && !Turnout.IsThrough(track.name);
        return diverging;
    }
}
