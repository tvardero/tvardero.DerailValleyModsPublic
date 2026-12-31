using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>Test settings, shown in the mod's entry in Unity Mod Manager.</summary>
public class Settings : UnityModManager.ModSettings
{
    private const string DEFAULT_TRACK = "[Y]_[HB]_[F-01-LP]";

    // A dwarf has a Medium and a Slow head only.
    private static readonly Aspect[] DwarfAspects = [Aspect.Stop, Aspect.Medium, Aspect.Slow, Aspect.Dark];

    private static readonly string[] Tracks = ["F-01-LP", "F-02-LP", "F-03-SP", "F-04-SP"];

    public bool ShowSignal = true;
    public string TrackName = DEFAULT_TRACK;
    public bool Westbound = true;
    public Aspect Aspect = Aspect.Stop;
    public bool ShowDwarf = true;
    public Aspect DwarfAspect = Aspect.Stop;
    public bool Spotlights = true;

    public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

    internal void Draw(TestSignal? signal)
    {
        ShowSignal = GUILayout.Toggle(ShowSignal, "Show test signal");

        GUILayout.Label("Harbor F track");
        var track = Array.FindIndex(Tracks, t => TrackName == TrackObjectName(t));
        var selected = GUILayout.SelectionGrid(track, Tracks, Tracks.Length);
        if (selected != track) TrackName = TrackObjectName(Tracks[selected]);

        Westbound = GUILayout.Toggle(Westbound, "Signal is for westbound trains");
        GUILayout.Label("Aspect");
        Aspect = (Aspect)GUILayout.SelectionGrid((int)Aspect, Enum.GetNames(typeof(Aspect)), 4);

        ShowDwarf = GUILayout.Toggle(ShowDwarf, "Show test dwarf");
        GUILayout.Label("Dwarf aspect");
        var dwarfAspect = Math.Max(0, Array.IndexOf(DwarfAspects, DwarfAspect));
        DwarfAspect = DwarfAspects[GUILayout.SelectionGrid(dwarfAspect, DwarfAspects.Select(a => a.ToString()).ToArray(), DwarfAspects.Length)];

        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");

        if (GUILayout.Button("Reset to defaults"))
        {
            ShowSignal = true;
            TrackName = DEFAULT_TRACK;
            Westbound = true;
            Aspect = Aspect.Stop;
            ShowDwarf = true;
            DwarfAspect = Aspect.Stop;
            Spotlights = true;
        }

        GUILayout.Label(signal?.Status ?? "");
    }

    private static string TrackObjectName(string track) => $"[Y]_[HB]_[{track}]";
}
