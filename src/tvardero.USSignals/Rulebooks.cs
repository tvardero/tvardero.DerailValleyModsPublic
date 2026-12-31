using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>The rulebooks there are to choose from: the built-in one and the files in the mod's Rulebooks folder.</summary>
internal static class Rulebooks
{
    public const string DEFAULT = "test";

    private static readonly Dictionary<string, Rulebook> Loaded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names to choose from, which are the file names.</summary>
    public static string[] Names { get; private set; } = [];

    public static void Load(string modPath, UnityModManager.ModEntry.ModLogger logger)
    {
        // Built in too, so that there is always a rulebook to fall back to. A file of the same name replaces it.
        using (var stream = typeof(Rulebooks).Assembly.GetManifestResourceStream($"{DEFAULT}.txt")!)
        using (var reader = new StreamReader(stream))
            Loaded[DEFAULT] = Rulebook.Parse(reader.ReadToEnd());

        var folder = Path.Combine(modPath, "Rulebooks");
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt") : [])
        {
            try
            {
                Loaded[Path.GetFileNameWithoutExtension(file)] = Rulebook.Parse(File.ReadAllText(file));
            }
            catch (Exception e)
            {
                logger.Error($"Rulebook {file} is left out. {e.Message}");
            }
        }

        Names = Loaded.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static bool Has(string name) => Loaded.ContainsKey(name);

    /// <summary>The named rulebook, or the default one if we do not have it.</summary>
    public static Rulebook Get(string name) => Loaded.TryGetValue(name, out var rulebook) ? rulebook : Loaded[DEFAULT];
}
