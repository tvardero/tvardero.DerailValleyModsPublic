using System.Collections;
using HarmonyLib;
using tvardero.USSignals.DvSignals;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// Leaves the switches as they are when a route is reserved, if the player wants that, and then fails the reservation of a
/// route they are not lined for. Every way DV Signals reserves, and its update of a reservation, lines the switches through one
/// method, which this skips, and reserves through another.
/// </summary>
internal sealed class AlignSwitchesPatch(string id, Settings options, UnityModManager.ModEntry.ModLogger logger)
{
    private static Settings _options = null!;
    private static Type _multiplayer = null!;

    /// <summary>Whether DV Signals is updating a reservation it already has, which is not a new attempt.</summary>
    private static bool _updating;

    private readonly Harmony _harmony = new($"{id}.align-switches");

    public void Install()
    {
        try
        {
            _options = options;
            var signal = Reflect.Find("Signals.Game.Signal");
            var reserver = Reflect.Find("Signals.Game.Railway.TrackReserver");
            _multiplayer = Reflect.Find("Signals.Game.MultiplayerIntegration");

            _harmony.Patch(signal.GetMethod("AlignAllSwitches")!, prefix: Method(nameof(Align)));
            _harmony.Patch(reserver.GetMethod("UpdateReservation", Reflect.STATIC)!,
                prefix: Method(nameof(UpdateStarts)), finalizer: Method(nameof(UpdateEnds)));
            _harmony.Patch(reserver.GetMethod("ReserveForSignal", Reflect.STATIC, null, [signal], null)!,
                prefix: Method(nameof(Reserve)));
        }
        catch (Exception e)
        {
            // Without all of it, reserving could leave switches unlined and still succeed.
            Uninstall();
            logger.LogException("Could not patch DV Signals, so reserving always aligns the switches", e);
        }
    }

    public void Uninstall() => _harmony.UnpatchAll(_harmony.Id);

    private static HarmonyMethod Method(string name) => new(typeof(AlignSwitchesPatch), name);

    private static bool Align() => _options.AlignSwitchesOnReserve;

    private static void UpdateStarts() => _updating = true;

    private static void UpdateEnds() => _updating = false;

    private static bool Reserve(object __0, ref bool __result)
    {
        if (_options.AlignSwitchesOnReserve || _updating) return true;

        // A multiplayer client only repeats what the host has reserved.
        if ((bool)Reflect.GetStatic(_multiplayer, "IsMpRunning")! && !(bool)Reflect.GetStatic(_multiplayer, "IsHost")!) return true;

        if (IsLined(__0)) return true;

        // DV Signals tells the player that the reservation failed.
        __result = false;
        return false;
    }

    /// <summary>Whether every switch on the signal's route is set for it.</summary>
    private static bool IsLined(object signal)
    {
        // As DV Signals does before it reserves, so that the route is the current one.
        signal.Get("Controller")!.Get("UpdateBlocks");
        if (signal.Get("Block") is not { } block) return true;

        foreach (var info in (Array)block.Get("Tracks")!)
        {
            if (!(bool)info.Get("IsJunctionTrack")!) continue;

            var track = info.Get("Track")!;
            var junction = track.Get("inJunction")!;
            var branch = ((IList)junction.Get("outBranches")!)[Convert.ToInt32(junction.Get("selectedBranch"))]!;
            if (!Equals(branch.Get("track"), track)) return false;
        }

        return true;
    }
}
