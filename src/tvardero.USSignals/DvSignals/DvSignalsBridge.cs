using System.Collections;
using System.Reflection;
using Signals.Common;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// Hands our signal pack to DV Signals. DV Signals only loads packs from Unity asset bundles, and its game assembly needs game
/// files to compile against, so this goes through reflection. Checked against DV Signals 1.1.3.
/// </summary>
internal sealed class DvSignalsBridge(string modId, UnityModManager.ModEntry.ModLogger logger)
{
    private const BindingFlags STATIC = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags INSTANCE = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private SignalPack? _pack;

    public string Status { get; private set; } = "";

    public void Register(Func<SignalPack> build)
    {
        if (_pack != null) return;

        try
        {
            var manager = Find("Signals.Game.SignalManager");
            var pack = build();
            Packs(manager)[modId] = pack;
            _pack = pack;

            var mod = Find("Signals.Game.SignalsMod");
            var settings = mod.GetProperty("Settings", STATIC)!.GetValue(null);
            var custom = settings.GetType().GetField("CustomPack", INSTANCE)!;

            // Select our pack, unless the player already picked another one.
            var selected = custom.GetValue(settings) as string;
            if (string.IsNullOrEmpty(selected)) custom.SetValue(settings, selected = modId);
            settings.GetType().GetMethod("RebuildKeys", INSTANCE)!.Invoke(settings, null);

            Status = selected == modId
                ? "US signals are the selected pack in DV Signals."
                : $"DV Signals uses the pack '{selected}'. Pick '{modId}' as Custom Pack in its settings and load the save again.";
            logger.Log(Status);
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
        Packs(Find("Signals.Game.SignalManager")).Remove(modId);
        _pack = null;
    }

    private static IDictionary Packs(Type manager) => (IDictionary)manager.GetField("InstalledPacks", STATIC)!.GetValue(null);

    private static Type Find(string name) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null)
        ?? throw new TypeLoadException($"{name} not found. Is DV Signals installed and enabled?");
}
