using System.Collections;
using System.Reflection;
using Signals.Common;
using tvardero.USSignals.Patches;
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
    private readonly DivergingRoutesPatch _diverging = new(modId, logger);
    private readonly SpurStopPatch _spurs = new(modId, logger);
    private readonly CrossingStopPatch _crossings = new(modId, logger);
    private readonly KeepPositionPatch _positions = new(modId, logger);
    private readonly AbsPatch _blocks = new(modId, logger);
    private readonly AlignSwitchesPatch _align = new(modId, options, logger);
    private SignalPack? _pack;

    /// <summary>DV Signals' settings and their field with the selected pack.</summary>
    private (object Settings, FieldInfo CustomPack)? _selection;

    /// <summary>
    /// Whether the mod is on and our pack is the one selected in DV Signals. Only then is anything of DV Signals changed.
    /// </summary>
    public static bool Active { get; private set; }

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

            var mod = Reflect.Find("Signals.Game.SignalsMod");
            var settings = mod.GetProperty("Settings", Reflect.STATIC)!.GetValue(null);
            var custom = settings.GetType().GetField("CustomPack", Reflect.INSTANCE)!;
            _selection = (settings, custom);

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

        Sync();
    }

    public void Unregister()
    {
        if (_pack == null) return;
        Packs(Reflect.Find("Signals.Game.SignalManager")).Remove(modId);
        _pack = null;
        Sync();
    }

    /// <summary>
    /// Puts our changes to DV Signals in or takes them out, following <see cref="Active" />. DV Signals says nothing when another
    /// pack is picked, so this is called every frame.
    /// </summary>
    public void Sync()
    {
        var active = _pack != null && _selection is var (settings, custom) && custom.GetValue(settings) as string == modId;
        if (active == Active) return;
        Active = active;

        try
        {
            if (active)
            {
                UsSignalPlacer.Install(_pack!, options, logger);
                _diverging.Install();
                _spurs.Install();
                _crossings.Install();
                _positions.Install();
                _blocks.Install();
                _align.Install();
            }
            else
            {
                UsSignalPlacer.Uninstall();
                _diverging.Uninstall();
                _spurs.Uninstall();
                _crossings.Uninstall();
                _positions.Uninstall();
                _blocks.Uninstall();
                _align.Uninstall();
            }

            // Signals already in the world keep every lamp while DV Signals' own code decides what they show.
            SignalVisual.RebuildAll();
        }
        catch (Exception e)
        {
            logger.LogException("DV Signals changes", e);
        }
    }

    private static IDictionary Packs(Type manager) => (IDictionary)manager.GetField("InstalledPacks", Reflect.STATIC)!.GetValue(null);
}
