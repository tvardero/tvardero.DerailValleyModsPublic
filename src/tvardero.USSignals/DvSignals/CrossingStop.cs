using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>The tracks that cross a signal's own between it and its switch.</summary>
internal sealed class CrossingGuard : MonoBehaviour
{
    public object[] Tracks = [];
}

/// <summary>
/// A signal shows stop while a train is on a track that crosses its own before its switch. The block of DV Signals starts beyond
/// the switch, so it does not see those. Answers for an aspect of ours with the id <see cref="ID" />, as <see cref="SpurStop" />.
/// </summary>
internal sealed class CrossingStop(string id, UnityModManager.ModEntry.ModLogger logger)
{
    public const string ID = "STOP_CROSSING";

    /// <summary>Whether an aspect is ours, so that each one is asked for its id only once.</summary>
    private static readonly ConditionalWeakTable<object, object> Ours = new();

    private static MethodInfo? _hasBogies;

    private readonly Harmony _harmony = new($"{id}.crossings");

    public void Install()
    {
        try
        {
            _hasBogies = Reflect.Find("Signals.Game.Extensions").GetMethod("HasBogies", Reflect.STATIC)!;
            var method = Reflect.Find("Signals.Game.Aspects.CombinationAspect").GetMethod("MeetsConditions")!;
            _harmony.Patch(method, postfix: new HarmonyMethod(typeof(CrossingStop), nameof(Postfix)));
        }
        catch (Exception e)
        {
            logger.LogException("Could not patch DV Signals, so a train on a crossing does not show stop", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    private static void Postfix(object __instance, ref bool __result)
    {
        if (!(bool)Ours.GetValue(__instance, aspect => (object)(aspect.Get("Id") as string == ID))) return;

        var guard = (__instance.Get("Definition") as Component)?.GetComponentInParent<CrossingGuard>();
        __result = guard != null && guard.Tracks.Any(track => (bool)_hasBogies!.Invoke(null, [track])!);
    }
}
