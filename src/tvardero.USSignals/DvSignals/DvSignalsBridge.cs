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
internal sealed class DvSignalsBridge(string modId, UnityModManager.ModEntry.ModLogger logger)
{
    private const BindingFlags STATIC = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags INSTANCE = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private SignalPack? _pack;
    private PropertyInfo? _running;
    private object? _promoted;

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

    /// <summary>
    /// DV Signals places dwarfs in yards as shunting signals, which the signal before them looks past. Once a world's signals
    /// are generated, this turns them into main line signals. Call every frame.
    /// </summary>
    public void PromoteDwarfs()
    {
        if (_pack == null) return;

        try
        {
            _running ??= Find("Signals.Game.SignalManager").GetProperty("Running", STATIC)!;
            if (!(bool)_running.GetValue(null)) return;

            // Declared on the game's SingletonBehaviour base class.
            var singleton = _running.DeclaringType!.BaseType!;
            var instance = singleton.GetProperty("Instance", STATIC) is { } property
                ? property.GetValue(null)
                : singleton.GetField("Instance", STATIC)!.GetValue(null);
            if (instance == null || ReferenceEquals(instance, _promoted)) return;
            _promoted = instance;

            var controllers = ((IEnumerable)instance.GetType().GetProperty("AllControllers", INSTANCE)!.GetValue(instance))
                              .Cast<object>()
                              .ToList();
            var count = 0;

            foreach (var controller in controllers)
            {
                var type = controller.GetType();
                var kind = type.GetField("Type", INSTANCE)!;
                if (kind.GetValue(controller).ToString() != "Shunting") continue;

                var definition = (Component)type.GetProperty("Definition", INSTANCE)!.GetValue(controller);
                if (definition.GetComponentInChildren<SignalVisual>(true) == null) continue; // another pack's

                kind.SetValue(controller, Enum.Parse(kind.FieldType, "Mainline"));
                count++;
            }

            // Blocks that ran past a dwarf now end at it.
            foreach (var controller in controllers)
                controller.GetType().GetMethod("FlagAllBlocksForUpdating", INSTANCE)!.Invoke(controller, null);

            logger.Log($"{count} dwarf signals now count as main signals.");
        }
        catch (Exception e)
        {
            _pack = null; // not once per frame
            logger.LogException("DV Signals dwarf signals", e);
        }
    }

    private static IDictionary Packs(Type manager) => (IDictionary)manager.GetField("InstalledPacks", STATIC)!.GetValue(null);

    private static Type Find(string name) =>
        AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null)
        ?? throw new TypeLoadException($"{name} not found. Is DV Signals installed and enabled?");
}
