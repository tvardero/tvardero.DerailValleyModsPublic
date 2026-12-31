using System.Collections;
using System.Reflection;
using Signals.Common;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// Hands our signal pack to DV Signals. DV Signals only loads packs from Unity asset bundles, and its game assembly needs game
/// files to compile against, so this goes through reflection. Checked against DV Signals 1.1.3.
/// </summary>
internal sealed class DvSignalsBridge(string modId, Settings options, UnityModManager.ModEntry.ModLogger logger)
{
    private readonly DivergingRoutes _diverging = new(modId);
    private SignalPack? _pack;

    /// <summary>Why the signals could not be added, or empty.</summary>
    public string Status { get; private set; } = "";

    public void Register(Func<SignalPack> build)
    {
        if (_pack != null) return;

        try
        {
            var manager = Reflect.Find("Signals.Game.SignalManager");
            var pack = build();
            Packs(manager)[modId] = pack;
            _pack = pack;
            UsSignalPlacer.Install(pack, options, logger);
            _diverging.Install();

            var mod = Reflect.Find("Signals.Game.SignalsMod");
            var settings = mod.GetProperty("Settings", Reflect.STATIC)!.GetValue(null);
            var custom = settings.GetType().GetField("CustomPack", Reflect.INSTANCE)!;

            // Select our pack, unless the player already picked another one.
            var selected = custom.GetValue(settings) as string;
            if (string.IsNullOrEmpty(selected)) custom.SetValue(settings, selected = modId);
            settings.GetType().GetMethod("RebuildKeys", Reflect.INSTANCE)!.Invoke(settings, null);

            logger.Log(selected == modId
                ? "US signals are the selected pack in DV Signals."
                : $"DV Signals uses the pack '{selected}'. Pick '{modId}' as Custom Pack in its settings and load the save again.");
        }
        catch (Exception e)
        {
            Status = "Could not add the signals to DV Signals, see the Unity Mod Manager log.";
            logger.LogException("DV Signals registration", e);
        }
    }

    public void Unregister()
    {
        if (_pack == null) return;
        UsSignalPlacer.Uninstall();
        _diverging.Uninstall();
        Packs(Reflect.Find("Signals.Game.SignalManager")).Remove(modId);
        _pack = null;
    }

    private static IDictionary Packs(Type manager) => (IDictionary)manager.GetField("InstalledPacks", Reflect.STATIC)!.GetValue(null);
}
