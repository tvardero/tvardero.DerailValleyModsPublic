using System.Reflection;
using HarmonyLib;
using UnityEngine;
using tvardero.USSignals.DvSignals;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// DV Signals moves every signal near a rail crossing past it after placement. Our placement already keeps clear of crossings,
/// so its signals stay where they were put.
/// </summary>
internal sealed class KeepPositionPatch(string id, UnityModManager.ModEntry.ModLogger logger)
{
    private readonly Harmony _harmony = new($"{id}.positions");

    public void Install()
    {
        try
        {
            var method = Reflect.Find("Signals.Game.Controllers.BasicSignalController")
                                .GetMethod("FixPositionDueToCrossing", Reflect.INSTANCE)!;
            _harmony.Patch(method, prefix: new HarmonyMethod(typeof(KeepPositionPatch), nameof(Prefix)));
        }
        catch (Exception e)
        {
            logger.LogException("Could not patch DV Signals, so it moves signals near rail crossings", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    private static bool Prefix(object __instance) =>
        (__instance.Get("Definition") as Component)?.GetComponentInChildren<OwnSignal>(true) == null;
}
