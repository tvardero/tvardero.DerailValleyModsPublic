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
    public float DistanceFromWestEnd = 40f;
    public float MastRightOffset = 2f;
    public float HeightAdjust;
    public Aspect Aspect = Aspect.Stop;
    public bool ShowDwarf = true;
    public float DwarfAhead = 8f;
    public float DwarfRightOffset = 2f;
    public Aspect DwarfAspect = Aspect.Stop;
    public float LensIntensity = 0.5f;
    public float GlareSize = 1f;
    public float GlareFalloff = 3f;
    public float HoodDistance = 30f;
    public bool Spotlights = true;
    public float CastStrength = 0.025f;
    public float HoodReflection = 0.5f;

    public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);

    internal void Draw(TestSignal? signal)
    {
        ShowSignal = GUILayout.Toggle(ShowSignal, "Show test signal");

        GUILayout.Label("Harbor F track");
        var track = Array.FindIndex(Tracks, t => TrackName == TrackObjectName(t));
        var selected = GUILayout.SelectionGrid(track, Tracks, Tracks.Length);
        if (selected != track) TrackName = TrackObjectName(Tracks[selected]);

        Westbound = GUILayout.Toggle(Westbound, "Signal is for westbound trains");
        DistanceFromWestEnd = Slider("Distance from west end, m", DistanceFromWestEnd, 0f, 430f);
        MastRightOffset = Slider("Offset to the right of the track, m", MastRightOffset, -6f, 6f);
        HeightAdjust = Slider("Height offset, m", HeightAdjust, -1.5f, 1.5f);

        GUILayout.Label("Aspect");
        Aspect = (Aspect)GUILayout.SelectionGrid((int)Aspect, Enum.GetNames(typeof(Aspect)), 4);

        ShowDwarf = GUILayout.Toggle(ShowDwarf, "Show test dwarf");
        DwarfAhead = Slider("Dwarf distance before the mast, m", DwarfAhead, -30f, 30f);
        DwarfRightOffset = Slider("Dwarf offset to the right of the track, m", DwarfRightOffset, -6f, 6f);

        GUILayout.Label("Dwarf aspect");
        var dwarfAspect = Math.Max(0, Array.IndexOf(DwarfAspects, DwarfAspect));
        DwarfAspect = DwarfAspects[GUILayout.SelectionGrid(dwarfAspect, DwarfAspects.Select(a => a.ToString()).ToArray(), DwarfAspects.Length)];

        LensIntensity = Slider("Lens brightness", LensIntensity, 0.1f, 2f);
        GlareSize = Slider("Glare size, 0 to turn off", GlareSize, 0f, 4f);
        GlareFalloff = Slider("Glare falloff with view angle", GlareFalloff, 0f, 10f);
        Spotlights = GUILayout.Toggle(Spotlights, "Lamps cast light");
        CastStrength = Snap(Slider("Lamp strength", CastStrength, 0f, 0.1f, "0.000"), 0.005f);
        HoodReflection = Slider("Light reflected in the hood", HoodReflection, 0f, 2f);
        HoodDistance = Slider("Hood reflection visible up to, m", HoodDistance, 2f, 100f, "0");

        if (GUILayout.Button("Reset to defaults"))
        {
            ShowSignal = true;
            TrackName = DEFAULT_TRACK;
            Westbound = true;
            DistanceFromWestEnd = 40f;
            MastRightOffset = 2f;
            HeightAdjust = 0f;
            Aspect = Aspect.Stop;
            ShowDwarf = true;
            DwarfAhead = 8f;
            DwarfRightOffset = 2f;
            DwarfAspect = Aspect.Stop;
            LensIntensity = 0.5f;
            GlareSize = 1f;
            GlareFalloff = 3f;
            HoodDistance = 30f;
            Spotlights = true;
            CastStrength = 0.025f;
            HoodReflection = 0.5f;
        }

        GUILayout.Label(signal?.Status ?? "");
    }

    private static string TrackObjectName(string track) => $"[Y]_[HB]_[{track}]";

    private static float Snap(float value, float step) => Mathf.Round(value / step) * step;

    private static float Slider(string label, float value, float min, float max, string format = "0.0")
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{label}: {value.ToString(format)}", GUILayout.Width(320f));
        value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(400f));
        GUILayout.EndHorizontal();
        return value;
    }
}
