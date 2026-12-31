using tvardero.USSignals.Rendering;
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

/// <summary>The settings that are the host's to choose in multiplayer. Everyone in the game uses the host's.</summary>
public record struct SharedSettings(HeadStyle MastStyle, HeadStyle DwarfStyle, RestrictingAspect Restricting, int TrainLength, string Rulebook);

/// <summary>Settings shown in the mod's entry in Unity Mod Manager.</summary>
public class Settings : UnityModManager.ModSettings
{
    private static readonly string[] StyleNames = ["Multi-chamber", "Searchlight", "Colour position light (B&O)", "Semaphore"];

    private static readonly string[] RestrictingNames = ["Lunar", "Flashing red", "Flashing yellow", "Solid yellow"];

    public HeadStyle MastStyle = HeadStyle.MultiChamber;
    public HeadStyle DwarfStyle = HeadStyle.MultiChamber;
    public RestrictingAspect Restricting = RestrictingAspect.Lunar;
    public string Rulebook = Rulebooks.DEFAULT;
    public bool Spotlights = true;

    /// <summary>Track between two switches shorter than this cannot hold a train, so it gets no signals. In metres.</summary>
    public int TrainLength = 200;

    private const int MIN_TRAIN_LENGTH = 50;
    private const int MAX_TRAIN_LENGTH = 2000;

    /// <summary>What is typed in the train length input, which may not be a number yet.</summary>
    private string? _trainLength;

    /// <summary>The multiplayer host's settings, while we are a client. Never saved, so our own stay as they were.</summary>
    private SharedSettings? _host;

    private SharedSettings Own => new(MastStyle, DwarfStyle, Restricting, TrainLength, Rulebook);

    /// <summary>The settings in effect.</summary>
    public SharedSettings Shared => _host ?? Own;

    /// <summary>The train length the loaded world's signals were placed with, if we placed them.</summary>
    internal int? PlacedTrainLength;

    /// <summary>
    /// What a client of ours should use. It places its own signals, so it needs the train length ours were placed with, not one
    /// changed since.
    /// </summary>
    public SharedSettings ForClients => Own with { TrainLength = PlacedTrainLength ?? TrainLength };

    /// <summary>The player pressed Save.</summary>
    public event Action? Saved;

    /// <summary>Takes the host's settings, or with null goes back to our own.</summary>
    public void FollowHost(SharedSettings? host)
    {
        if (host is { Rulebook: var name } && !Rulebooks.Has(name)) Debug.LogWarning($"[US Signals] {MissingRulebook(name)}");
        _host = host;
        _trainLength = null;
        SignalVisual.RebuildAll();
    }

    public override void Save(UnityModManager.ModEntry modEntry)
    {
        Save(this, modEntry);
        Saved?.Invoke();
    }

    private bool _debug;
    private string _dumpResult = "";

    internal void Draw(string status, Func<string> dump)
    {
        var following = _host != null;
        if (following) GUILayout.Label("The host's signal settings are in use. Yours come back when you leave the game.");

        var shared = Shared;
        GUI.enabled = !following;
        RulebookDropdown(shared);
        var mast = (HeadStyle)Dropdown("Mast signal style", (int)shared.MastStyle, StyleNames);
        var dwarf = (HeadStyle)Dropdown("Dwarf signal style", (int)shared.DwarfStyle, StyleNames);
        var note = shared.Restricting == RestrictingAspect.Lunar ? null : "B&O signals have their own lunar lamps and always use lunar for restricting.";
        var restricting = (RestrictingAspect)Dropdown("Restricting aspect", (int)shared.Restricting, RestrictingNames, note);
        if (!following) (MastStyle, DwarfStyle, Restricting) = (mast, dwarf, restricting);
        TrainLengthInput(shared.TrainLength);
        GUI.enabled = true;

        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        GUILayout.Label("Signal looks change when you press Save.");
        if (status.Length > 0) GUILayout.Label(status);

        _debug = GUILayout.Toggle(_debug, "Debug");
        if (!_debug) return;

        if (GUILayout.Button("Dump signal placement", GUILayout.Width(250))) _dumpResult = dump();
        if (_dumpResult.Length > 0) GUILayout.Label(_dumpResult);
    }

    private void RulebookDropdown(SharedSettings shared)
    {
        var name = shared.Rulebook;
        var found = Rulebooks.Has(name);
        // One we do not have is listed too, so that it shows as selected.
        string[] names = found ? Rulebooks.Names : [..Rulebooks.Names, name];
        var selected = Array.FindIndex(names, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

        string? warning = null;
        if (!found) warning = MissingRulebook(name);
        else if (shared.MastStyle == HeadStyle.ColourPosition || shared.DwarfStyle == HeadStyle.ColourPosition)
            warning = "B&O signals have their own aspects and ignore the rulebook.";

        var choice = Dropdown("Rulebook", selected, names, warning);
        if (_host == null && choice != selected) Rulebook = names[choice];
    }

    private static string MissingRulebook(string name) =>
        $"You do not have the rulebook \"{name}\", so signals show \"{Rulebooks.DEFAULT}\". " +
        $"Put {name}.txt in the mod's Rulebooks folder and restart the game.";

    private void TrainLengthInput(int shown)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Train length, m", GUILayout.Width(200));
        _trainLength = GUILayout.TextField(_trainLength ?? shown.ToString(), 4, GUILayout.Width(80));
        if (_host == null && int.TryParse(_trainLength, out var length)) TrainLength = Math.Max(MIN_TRAIN_LENGTH, Math.Min(MAX_TRAIN_LENGTH, length));
        GUILayout.Label($"{MIN_TRAIN_LENGTH} to {MAX_TRAIN_LENGTH}. Signals only move when a save is loaded.");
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
