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

/// <summary>Settings shown in the mod's entry in Unity Mod Manager.</summary>
public class Settings : UnityModManager.ModSettings
{
    private static readonly string[] StyleNames = ["Multi-chamber", "Searchlight", "Colour position light (B&O)", "Semaphore"];

    public HeadStyle MastStyle = HeadStyle.MultiChamber;
    public HeadStyle DwarfStyle = HeadStyle.MultiChamber;
    public bool Spotlights = true;

    public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

    internal void Draw(string status)
    {
        MastStyle = Dropdown("Mast signal style", MastStyle);
        DwarfStyle = Dropdown("Dwarf signal style", DwarfStyle);
        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        GUILayout.Label("Styles change when you press Save.");
        GUILayout.Label(status);
    }

    private static HeadStyle Dropdown(string label, HeadStyle style)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(200));
        var selected = (int)style;
        UnityModManager.UI.PopupToggleGroup(ref selected, StyleNames, label);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        return (HeadStyle)selected;
    }
}
