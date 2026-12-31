using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>The rulebooks there are to choose from: the built-in one and the files in the mod's Rulebooks folder.</summary>
internal static class Rulebooks
{
    public const string DEFAULT = "test";

    private static readonly Dictionary<string, Rulebook> Loaded = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Broken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names to choose from. A file with an error is listed by its file name, as its name may not be readable.</summary>
    public static string[] Names { get; private set; } = [];

    /// <summary>The one inside the DLL, for when a file with the default name cannot be used.</summary>
    private static Rulebook _builtIn = null!;

    public static void Load(string modPath, UnityModManager.ModEntry.ModLogger logger)
    {
        // Built in too, so that there is always a rulebook to fall back to. A file with the same "name" replaces it.
        using (var stream = typeof(Rulebooks).Assembly.GetManifestResourceStream($"{DEFAULT}.json")!)
        using (var reader = new StreamReader(stream))
            Loaded[DEFAULT] = _builtIn = Rulebook.Parse(reader.ReadToEnd());

        var folder = Path.Combine(modPath, "Rulebooks");
        // The mod's own file first, so that a copy of it which kept the name is the one reported.
        var files = (Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : [])
            .OrderBy(file => !Path.GetFileNameWithoutExtension(file).Equals(DEFAULT, StringComparison.OrdinalIgnoreCase))
            .ThenBy(file => file, StringComparer.OrdinalIgnoreCase);
        var fromFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            try
            {
                var rulebook = Rulebook.Parse(File.ReadAllText(file));
                if (!fromFiles.Add(rulebook.Name)) throw new FormatException($"Another file already has the name \"{rulebook.Name}\".");
                Loaded[rulebook.Name] = rulebook;
            }
            catch (Exception e)
            {
                Broken[Path.GetFileNameWithoutExtension(file)] = $"{Path.GetFileName(file)} has an error. {e.Message}";
                logger.Error($"Rulebook {file} is not used. {e.Message}");
            }
        }

        foreach (var rulebook in Loaded)
        {
            if (rulebook.Value.Warning() is { } warning) logger.Warning($"Rulebook {rulebook.Key}: {warning}");
            if (rulebook.Value.HasDistant) logger.Log($"Rulebook {rulebook.Key}: distant signals are not available yet.");
            if (rulebook.Value.HasAbs) logger.Log($"Rulebook {rulebook.Key}: intermediate block signals are not available yet.");
        }

        Names = Loaded.Keys.Union(Broken.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Why the named rulebook is not the one in effect, or null if it is.</summary>
    public static string? Problem(string name)
    {
        // A broken test.json leaves the built-in one, which is worth telling too.
        if (Broken.TryGetValue(name, out var error)) return $"{error} Signals show the built-in or default \"{DEFAULT}\" instead.";
        return Loaded.TryGetValue(name, out var rulebook)
            ? rulebook.Warning()
            : $"You do not have the rulebook \"{name}\", so signals show \"{DEFAULT}\". " +
              "Put its file in the mod's Rulebooks folder and restart the game.";
    }

    /// <summary>The named rulebook, or the default one if we do not have it or cannot use it yet.</summary>
    public static Rulebook Get(string name)
    {
        if (Loaded.TryGetValue(name, out var rulebook) && rulebook.Usable) return rulebook;
        return Loaded[DEFAULT].Usable ? Loaded[DEFAULT] : _builtIn;
    }
}
