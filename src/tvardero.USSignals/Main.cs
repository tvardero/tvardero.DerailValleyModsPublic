using System.Reflection;
using tvardero.JetBrains.Annotations;
using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Hud;
using tvardero.USSignals.Rendering;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>Entry point called by Unity Mod Manager.</summary>
[PublicAPI]
public static class Main
{
    private static Settings _settings = null!;
    private static DvSignalsBridge _bridge = null!;

    [UsedImplicitly]
    public static bool Load(UnityModManager.ModEntry modEntry)
    {
        _settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
        HudIcons.Setup(modEntry.Path);
        Rulebooks.Load(modEntry.Path, modEntry.Logger);
        SignalPlacementFile.Setup(modEntry.Path, modEntry.Logger);
        _settings.Rulebook = Rulebooks.Renamed(_settings.Rulebook);
        SignalVisual.Setup(_settings, new ModelLibrary(modEntry.Path), modEntry.Logger);
        _bridge = new DvSignalsBridge(modEntry.Info.Id, _settings, modEntry.Logger);

        modEntry.OnToggle = OnToggle;
        modEntry.OnUpdate = (_, _) =>
        {
            _bridge.Sync();
            SignalShowcase.Sync(_settings);
        };
        modEntry.OnGUI = _ => _settings.Draw(_bridge.Status, () => UsSignalPlacer.Dump(modEntry.Path));
        modEntry.OnSaveGUI = entry =>
        {
            _settings.Save(entry);
            SignalVisual.RebuildAll();
        };

        _bridge.Register(() => PackBuilder.Build(modEntry.Info));
        StartMultiplayer(modEntry);
        return true;
    }

    /// <summary>
    /// The multiplayer code is a separate assembly, because it cannot load without the Multiplayer mod.
    /// Info.json makes that mod load before ours.
    /// </summary>
    private static void StartMultiplayer(UnityModManager.ModEntry modEntry)
    {
        if (UnityModManager.FindMod("Multiplayer") is not { Active: true }) return;

        try
        {
            Assembly.LoadFrom(Path.Combine(modEntry.Path, "tvardero.USSignals.Multiplayer.dll"))
                    .GetType("tvardero.USSignals.Multiplayer.MultiplayerSync", true)
                    .GetMethod("Start")!
                    .Invoke(null, [_settings]);
        }
        catch (Exception e)
        {
            modEntry.Logger.LogException("Multiplayer support", e);
        }
    }

    private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enabled)
    {
        // Signals already in the world stay until the save is loaded again.
        if (enabled) _bridge.Register(() => PackBuilder.Build(modEntry.Info));
        else
        {
            _bridge.Unregister();
            SignalShowcase.Remove();
        }

        return true;
    }
}
