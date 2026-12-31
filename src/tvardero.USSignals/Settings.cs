using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>How the signal heads look.</summary>
public enum HeadStyle
{
    MultiChamber,
    Searchlight,
    ColourPosition,
    Semaphore,
}

/// <summary>What the bottom head shows for restricting.</summary>
public enum RestrictingAspect
{
    Lunar,
    FlashingRed,
    FlashingYellow,
    Yellow,
}

/// <summary>Settings shown in the mod's entry in Unity Mod Manager.</summary>
public class Settings : UnityModManager.ModSettings
{
    private static readonly string[] StyleNames = ["Multi-chamber", "Searchlight", "Colour position light (B&O)", "Semaphore"];

    private static readonly string[] RestrictingNames = ["Lunar", "Flashing red", "Flashing yellow", "Solid yellow"];

    public HeadStyle MastStyle = HeadStyle.MultiChamber;
    public HeadStyle DwarfStyle = HeadStyle.MultiChamber;
    public RestrictingAspect Restricting = RestrictingAspect.Lunar;
    public bool Spotlights = true;

    public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

    internal void Draw(string status)
    {
        MastStyle = (HeadStyle)Dropdown("Mast signal style", (int)MastStyle, StyleNames);
        DwarfStyle = (HeadStyle)Dropdown("Dwarf signal style", (int)DwarfStyle, StyleNames);
        Restricting = (RestrictingAspect)Dropdown("Restricting aspect", (int)Restricting, RestrictingNames);
        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        GUILayout.Label("B&O signals have their own lunar lamps and always use lunar for restricting.");
        GUILayout.Label("Signals change when you press Save.");
        GUILayout.Label(status);
    }

    private static int Dropdown(string label, int selected, string[] names)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(200));
        UnityModManager.UI.PopupToggleGroup(ref selected, names, label);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        return selected;
    }
}
