using System.Runtime.CompilerServices;
using HarmonyLib;
using tvardero.USSignals.DvSignals;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// A signal whose switches are lined into a spur shows stop, reserved or not. DV Signals has no aspect that asks where the track
/// leads, so this answers for an aspect of ours with the id <see cref="ID" />: a combination of nothing, which is never met
/// without the patch.
/// </summary>
internal sealed class SpurStopPatch(string id, UnityModManager.ModEntry.ModLogger logger)
{
    public const string ID = "STOP_SPUR";

    /// <summary>The game's tracks that are spurs, of the last placement.</summary>
    public static readonly HashSet<object> Tracks = [];

    /// <summary>Whether an aspect is ours, so that each one is asked for its id only once.</summary>
    private static readonly ConditionalWeakTable<object, object> Ours = new();

    private readonly Harmony _harmony = new($"{id}.spurs");

    public void Install()
    {
        try
        {
            var method = Reflect.Find("Signals.Game.Aspects.CombinationAspect").GetMethod("MeetsConditions")!;
            _harmony.Patch(method, postfix: new HarmonyMethod(typeof(SpurStopPatch), nameof(Postfix)));
        }
        catch (Exception e)
        {
            logger.LogException("Could not patch DV Signals, so a route into a spur does not show stop", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    private static void Postfix(object __instance, ref bool __result)
    {
        if (!(bool)Ours.GetValue(__instance, aspect => (object)(aspect.Get("Id") as string == ID))) return;

        var block = __instance.Get("Block");
        __result = block != null && ((Array)block.Get("Tracks")!).Cast<object>().Any(info => Tracks.Contains(info.Get("Track")!));
    }
}
