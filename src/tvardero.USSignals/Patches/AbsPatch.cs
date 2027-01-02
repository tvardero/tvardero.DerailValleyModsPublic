using System.Reflection;
using HarmonyLib;
using Signals.Common.Aspects;
using tvardero.USSignals.DvSignals;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// Intermediate block signals, which DV Signals has none of. An intermediate signal shows what <see cref="AbsBlocks" /> says. A
/// controlled signal in front of a line with them protects only the first block, and takes the first intermediate signal for its
/// next one.
/// </summary>
internal sealed class AbsPatch(string id, UnityModManager.ModEntry.ModLogger logger)
{
    private readonly Harmony _harmony = new($"{id}.blocks");

    public void Install()
    {
        try
        {
            foreach (var (aspect, postfix) in new[]
                     {
                         ("CombinationAspect", nameof(Own)),
                         ("TrainDetectedAspect", nameof(Occupied)),
                         ("IsNextAspectAnyAspect", nameof(Next)),
                     })
            {
                var method = Reflect.Find($"Signals.Game.Aspects.{aspect}").GetMethod("MeetsConditions")!;
                _harmony.Patch(method, postfix: new HarmonyMethod(typeof(AbsPatch), postfix));
            }
        }
        catch (Exception e)
        {
            logger.LogException("Could not patch DV Signals, so intermediate signals do not work", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    /// <summary>The aspects that are never met by themselves.</summary>
    private static void Own(object __instance, ref bool __result)
    {
        if (LoadedRailway.Current?.Blocks is not { } blocks) return;

        var aspect = __instance.Get("Id") as string;
        if (aspect is not (AbsBlocks.STOP or AbsBlocks.DIVERGING or AbsBlocks.APPROACH or AbsBlocks.ADVANCE
                or AbsBlocks.ADVANCE_DIVERGING or AbsBlocks.RESTRICTING or AbsBlocks.ADVANCE_RESTRICTING)) return;

        var signal = __instance.Get("Signal")!;
        if (signal.Get("Controller")?.Get("Definition") is not Component definition) return;

        if (definition.GetComponent<AbsMarker>() is { } marker)
        {
            __result = blocks.State(marker.Line, marker.Index) == aspect switch
            {
                AbsBlocks.STOP => BlockState.Stop,
                AbsBlocks.DIVERGING => BlockState.ApproachDiverging,
                AbsBlocks.APPROACH => BlockState.Approach,
                AbsBlocks.ADVANCE_DIVERGING => BlockState.AdvanceApproachDiverging,
                AbsBlocks.RESTRICTING => BlockState.ApproachRestricting,
                AbsBlocks.ADVANCE_RESTRICTING => BlockState.AdvanceApproachRestricting,
                _ => BlockState.AdvanceApproach,
            };
        }
        else if (aspect == AbsBlocks.ADVANCE)
        {
            __result = blocks.EntryOf(signal) is { Next: BlockState.Approach or BlockState.ApproachRestricting }
                       && LoadedRailway.Current.Map.Variables.AbsStates == 4;
        }
    }

    private static void Occupied(object __instance, ref bool __result)
    {
        if (EntryOf(__instance) is { } entry) __result = entry.Occupied;
    }

    private static void Next(object __instance, ref bool __result)
    {
        if (__instance.Get("Definition") is not IsNextAspectAnyAspectDefinition definition || EntryOf(__instance) is not { } entry)
            return;

        var shown = entry.Next switch
        {
            BlockState.Stop => AbsBlocks.STOP,
            BlockState.Approach => AbsBlocks.APPROACH,
            BlockState.AdvanceApproach => AbsBlocks.ADVANCE,
            BlockState.ApproachDiverging => AbsBlocks.DIVERGING,
            // With four states the signal shows advance approach in front of it, as in front of approach.
            BlockState.ApproachRestricting => LoadedRailway.Current!.Map.Variables.AbsStates == 4
                ? AbsBlocks.APPROACH
                : "APPROACH_RESTRICTING",
            _ => "CLEAR",
        };
        __result = definition.NextIds.Contains(shown);
    }

    /// <summary>For an aspect of a controlled signal of ours.</summary>
    private static AbsBlocks.Entry? EntryOf(object aspect)
    {
        if (LoadedRailway.Current?.Blocks is not { } blocks) return null;

        var signal = aspect.Get("Signal")!;
        return signal.Get("Controller")?.Get("Definition") is Component definition
               && definition.GetComponentInChildren<OwnSignal>(true) != null && definition.GetComponent<AbsMarker>() == null
            ? blocks.EntryOf(signal)
            : null;
    }
}
