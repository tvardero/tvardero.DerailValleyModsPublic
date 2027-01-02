using HarmonyLib;
using tvardero.USSignals.DvSignals;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// Leaves the switches as they are when a route is reserved, if the player wants that. Every way DV Signals reserves, and its
/// update of a reservation, lines the switches through one method, which this skips.
/// </summary>
internal sealed class AlignSwitchesPatch(string id, Settings options, UnityModManager.ModEntry.ModLogger logger)
{
    private static Settings _options = null!;

    private readonly Harmony _harmony = new($"{id}.align-switches");

    public void Install()
    {
        try
        {
            _options = options;
            var method = Reflect.Find("Signals.Game.Signal").GetMethod("AlignAllSwitches")!;
            _harmony.Patch(method, prefix: new HarmonyMethod(typeof(AlignSwitchesPatch), nameof(Prefix)));
        }
        catch (Exception e)
        {
            logger.LogException("Could not patch DV Signals, so reserving always aligns the switches", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    private static bool Prefix() => _options.AlignSwitchesOnReserve;
}
