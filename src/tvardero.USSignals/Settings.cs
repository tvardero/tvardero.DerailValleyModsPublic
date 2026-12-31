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

    /// <summary>Track between two switches shorter than this cannot hold a train, so it gets no signals. In metres.</summary>
    public int TrainLength = 200;

    private const int MIN_TRAIN_LENGTH = 50;
    private const int MAX_TRAIN_LENGTH = 2000;

    /// <summary>What is typed in the train length input, which may not be a number yet.</summary>
    private string? _trainLength;

    public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

    private bool _debug;
    private string _dumpResult = "";

    internal void Draw(string status, Func<string> dump)
    {
        MastStyle = (HeadStyle)Dropdown("Mast signal style", (int)MastStyle, StyleNames);
        DwarfStyle = (HeadStyle)Dropdown("Dwarf signal style", (int)DwarfStyle, StyleNames);
        var note = Restricting == RestrictingAspect.Lunar ? null : "B&O signals have their own lunar lamps and always use lunar for restricting.";
        Restricting = (RestrictingAspect)Dropdown("Restricting aspect", (int)Restricting, RestrictingNames, note);
        TrainLengthInput();
        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        GUILayout.Label("Signal looks change when you press Save.");
        if (status.Length > 0) GUILayout.Label(status);

        _debug = GUILayout.Toggle(_debug, "Debug");
        if (!_debug) return;

        if (GUILayout.Button("Dump signal placement", GUILayout.Width(250))) _dumpResult = dump();
        if (_dumpResult.Length > 0) GUILayout.Label(_dumpResult);
    }

    private void TrainLengthInput()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Train length, m", GUILayout.Width(200));
        _trainLength = GUILayout.TextField(_trainLength ?? TrainLength.ToString(), 4, GUILayout.Width(80));
        if (int.TryParse(_trainLength, out var length)) TrainLength = Math.Max(MIN_TRAIN_LENGTH, Math.Min(MAX_TRAIN_LENGTH, length));
        GUILayout.Label($"{MIN_TRAIN_LENGTH} to {MAX_TRAIN_LENGTH}. Press Save, then load the save again to move signals.");
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    private static int Dropdown(string label, int selected, string[] names, string? warning = null)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(200));
        UnityModManager.UI.PopupToggleGroup(ref selected, names, label);
        if (warning != null)
        {
            var colour = GUI.contentColor;
            GUI.contentColor = Color.yellow;
            GUILayout.Label(warning);
            GUI.contentColor = colour;
        }
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        return selected;
    }
}
