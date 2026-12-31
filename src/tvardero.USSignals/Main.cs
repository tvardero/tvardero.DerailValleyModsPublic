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
        SignalVisual.Setup(_settings, new ModelLibrary(modEntry.Path), modEntry.Logger);
        _bridge = new DvSignalsBridge(modEntry.Info.Id, _settings, modEntry.Logger);

        modEntry.OnToggle = OnToggle;
        modEntry.OnUpdate = (_, _) => _bridge.Sync();
        modEntry.OnGUI = _ => _settings.Draw(_bridge.Status, () => UsSignalPlacer.Dump(modEntry.Path));
        modEntry.OnSaveGUI = entry =>
        {
            _settings.Save(entry);
            SignalVisual.RebuildAll();
        };

        _bridge.Register(() => PackBuilder.Build(modEntry.Info));
        return true;
    }

    private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enabled)
    {
        // Signals already in the world stay until the save is loaded again.
        if (enabled) _bridge.Register(() => PackBuilder.Build(modEntry.Info));
        else _bridge.Unregister();
        return true;
    }
}
