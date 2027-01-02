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
    PositionLight,
    ColourPositionPrr,
}

/// <summary>The settings that are the host's to choose in multiplayer. Everyone in the game uses the host's.</summary>
/// <param name="Platforms">The Passenger Jobs platforms signals are placed with. Read at placement, so empty as our own.</param>
/// <param name="Placed">The placement variables of the host's signals, as JSON. Empty as our own.</param>
public record struct SharedSettings(HeadStyle MastStyle, HeadStyle DwarfStyle, HeadStyle DistantStyle, HeadStyle AbsStyle,
                                    string Rulebook, string Platforms, string Placed);

/// <summary>Settings shown in the mod's entry in Unity Mod Manager.</summary>
public class Settings : UnityModManager.ModSettings
{
    private static readonly string[] StyleNames = ["Multi-chamber", "Searchlight", "Colour position light (B&O)", "Semaphore", "Position light (PRR)",
        "Colour position light (PRR)"];

    public HeadStyle MastStyle = HeadStyle.MultiChamber;
    public HeadStyle DwarfStyle = HeadStyle.MultiChamber;
    public HeadStyle DistantStyle = HeadStyle.MultiChamber;
    public HeadStyle AbsStyle = HeadStyle.MultiChamber;
    public string Rulebook = Rulebooks.DEFAULT;
    public bool Spotlights = true;

    /// <summary>Whether reserving a route also lines its switches. In multiplayer the host does the lining, so theirs counts.</summary>
    public bool AlignSwitchesOnReserve = true;

    /// <summary>The multiplayer host's settings, while we are a client. Never saved, so our own stay as they were.</summary>
    private SharedSettings? _host;

    private SharedSettings Own => new(MastStyle, DwarfStyle, DistantStyle, AbsStyle, Rulebook, "", "");

    /// <summary>The settings in effect.</summary>
    public SharedSettings Shared => _host ?? Own;

    /// <summary>The platforms of Passenger Jobs the loaded world's signals were placed with, if we placed them.</summary>
    internal string PlacedPlatforms = "";

    /// <summary>The same for the placement variables.</summary>
    internal string PlacedVariables = "";

    /// <summary>Whether a multiplayer host's settings are in use.</summary>
    internal bool FollowingHost => _host != null;

    /// <summary>
    /// What a client of ours should use. It places its own signals, so it needs the platforms and placement variables ours
    /// were placed with, not ones changed since, or ones of its own.
    /// </summary>
    public SharedSettings ForClients => Own with { Platforms = PlacedPlatforms, Placed = PlacedVariables };

    /// <summary>The player pressed Save.</summary>
    public event Action? Saved;

    /// <summary>Takes the host's settings, or with null goes back to our own.</summary>
    public void FollowHost(SharedSettings? host)
    {
        if (host is { } shared && Rulebooks.Problem(shared.Rulebook) is { } problem) Debug.LogWarning($"[US Signals] {problem}");
        _host = host;
        SignalVisual.RebuildAll();
    }

    public override void Save(UnityModManager.ModEntry modEntry)
    {
        Save(this, modEntry);
        Saved?.Invoke();
    }

    private readonly RulebookButtons _rulebookButtons = new();

    /// <summary>Debug: every signal model on display. Not saved.</summary>
    internal bool Showcase;

    private bool _debug;
    private string _dumpResult = "";

    internal void Draw(string status, Func<string> dump)
    {
        var following = _host != null;
        if (following) GUILayout.Label("The host's signal settings are in use. Yours come back when you leave the game.");

        var shared = Shared;
        GUI.enabled = !following;
        RulebookDropdown(shared);
        GUI.enabled = true;
        _rulebookButtons.Draw();
        GUI.enabled = !following;
        var mast = (HeadStyle)Dropdown("Mast signal style", (int)shared.MastStyle, StyleNames);
        var dwarf = (HeadStyle)Dropdown("Dwarf signal style", (int)shared.DwarfStyle, StyleNames);
        var distant = (HeadStyle)Dropdown("Distant signal style", (int)shared.DistantStyle, StyleNames);
        var abs = (HeadStyle)Dropdown("Intermediate (ABS) signal style", (int)shared.AbsStyle, StyleNames);
        if (!following) (MastStyle, DwarfStyle, DistantStyle, AbsStyle) = (mast, dwarf, distant, abs);
        GUI.enabled = true;

        GUI.enabled = !following;
        AlignSwitchesOnReserve = GUILayout.Toggle(AlignSwitchesOnReserve, "Align switches on reserve");
        GUI.enabled = true;
        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        GUILayout.Label("Signal looks change when you press Save. Which signals a rulebook places applies when a save is loaded.");
        if (status.Length > 0) GUILayout.Label(status);
        foreach (var error in SignalStyle.Errors) GUILayout.Label(error);

        _debug = GUILayout.Toggle(_debug, "Debug");
        if (!_debug) return;

        Showcase = GUILayout.Toggle(Showcase, "Showcase all signals by the Harbor station office");
        if (SignalShowcase.Status.Length > 0) GUILayout.Label(SignalShowcase.Status);

        if (GUILayout.Button("Dump signal placement", GUILayout.Width(250))) _dumpResult = dump();
        if (_dumpResult.Length > 0) GUILayout.Label(_dumpResult);
    }

    private void RulebookDropdown(SharedSettings shared)
    {
        var name = shared.Rulebook;
        // One we do not have is listed too, so that it shows as selected.
        var names = Rulebooks.Names;
        if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names = [..names, name];
        var selected = Array.FindIndex(names, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));

        var warning = Rulebooks.Problem(name);
        HeadStyle[] styles = [shared.MastStyle, shared.DwarfStyle, shared.DistantStyle, shared.AbsStyle];
        if (warning == null && styles.Any(HasOwnAspects))
            warning = "B&O and PRR signals have their own aspects and ignore the rulebook's.";

        var choice = Dropdown("Rulebook", selected, names, warning);
        if (_host == null && choice != selected) Rulebook = names[choice];
    }

    private static bool HasOwnAspects(HeadStyle style) =>
        style is HeadStyle.ColourPosition or HeadStyle.PositionLight or HeadStyle.ColourPositionPrr;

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
