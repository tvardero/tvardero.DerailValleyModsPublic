using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>The rulebooks there are to choose from: the built-in one and the files in the mod's Rulebooks folder.</summary>
internal static class Rulebooks
{
    public const string DEFAULT = "test";

    private static readonly Dictionary<string, Rulebook> Loaded = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Broken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names to choose from, which are the file names, with the files that have errors.</summary>
    public static string[] Names { get; private set; } = [];

    /// <summary>The one in the mod's file of the DLL, for when a file of the default name cannot be used.</summary>
    private static Rulebook _builtIn = null!;

    public static void Load(string modPath, UnityModManager.ModEntry.ModLogger logger)
    {
        // Built in too, so that there is always a rulebook to fall back to. A file of the same name replaces it.
        using (var stream = typeof(Rulebooks).Assembly.GetManifestResourceStream($"{DEFAULT}.json")!)
        using (var reader = new StreamReader(stream))
            Loaded[DEFAULT] = _builtIn = Rulebook.Parse(reader.ReadToEnd());

        var folder = Path.Combine(modPath, "Rulebooks");
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : [])
        {
            var name = Path.GetFileNameWithoutExtension(file);
            try
            {
                Loaded[name] = Rulebook.Parse(File.ReadAllText(file));
            }
            catch (Exception e)
            {
                Broken[name] = $"{Path.GetFileName(file)} has an error. {e.Message}";
                logger.Error($"Rulebook {file} is not used. {e.Message}");
            }
        }

        foreach (var rulebook in Loaded)
        {
            if (rulebook.Value.Warning() is { } warning) logger.Warning($"Rulebook {rulebook.Key}: {warning}");
            if (rulebook.Value.AddDistantSignals) logger.Log($"Rulebook {rulebook.Key}: distant signals are not available yet.");
            if (rulebook.Value.AddAbs) logger.Log($"Rulebook {rulebook.Key}: intermediate block signals are not available yet.");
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
              $"Put {name}.json in the mod's Rulebooks folder and restart the game.";
    }

    /// <summary>The named rulebook, or the default one if we do not have it or cannot use it yet.</summary>
    public static Rulebook Get(string name)
    {
        if (Loaded.TryGetValue(name, out var rulebook) && rulebook.Usable) return rulebook;
        return Loaded[DEFAULT].Usable ? Loaded[DEFAULT] : _builtIn;
    }
}
