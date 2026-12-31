using tvardero.JetBrains.Annotations;
using tvardero.USSignals.Rendering;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>Entry point called by Unity Mod Manager.</summary>
[PublicAPI]
public static class Main
{
    private static Settings _settings = null!;
    private static TestSignal? _signal;

    [UsedImplicitly]
    public static bool Load(UnityModManager.ModEntry modEntry)
    {
        _settings = UnityModManager.ModSettings.Load<Settings>(modEntry);

        modEntry.OnToggle = OnToggle;
        modEntry.OnUpdate = OnUpdate;
        modEntry.OnGUI = _ => _settings.Draw(_signal);
        modEntry.OnSaveGUI = entry => _settings.Save(entry);

        _signal = new TestSignal(new ModelLibrary(modEntry.Path), modEntry.Logger);
        return true;
    }

    private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enabled)
    {
        if (!enabled) _signal?.Remove();
        return true;
    }

    private static void OnUpdate(UnityModManager.ModEntry modEntry, float deltaTime)
    {
        if (modEntry.Active) _signal?.Update(_settings);
    }
}
