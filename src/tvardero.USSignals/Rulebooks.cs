using Newtonsoft.Json.Linq;
using tvardero.USSignals.Rendering;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>
/// The rulebooks there are to choose from: the built-in one and the files in the mod's Rulebooks folder. The B&amp;O and PRR
/// aspects are in its BnOStyleHeads and PRRStyleHeads folders, and are not among them.
/// </summary>
internal static class Rulebooks
{
    public const string DEFAULT = "Default - route signalling";

    /// <summary>The default rulebook's file.</summary>
    private const string DEFAULT_FILE = "Default-RouteSignalling.json";

    /// <summary>
    /// What that file was called up to 0.14.2. An update leaves it in the folder, where it is passed over as long as it has one
    /// of the default rulebook's names.
    /// </summary>
    private const string OLD_DEFAULT_FILE = "test.json";

    /// <summary>What the default rulebook was called up to 0.14.0.</summary>
    private const string OLD_DEFAULT = "test";

    private static readonly Dictionary<string, Rulebook> Loaded = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Broken = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names to choose from. A file with an error is listed by its file name, as its name may not be readable.</summary>
    public static string[] Names { get; private set; } = [];

    /// <summary>The one inside the DLL, for when a file with the default name cannot be used.</summary>
    private static Rulebook _builtIn = null!;

    private static readonly Dictionary<SignallingType, CplRulebook> Cpl = [];

    private static readonly Dictionary<SignallingType, Rulebook> Prr = [];

    /// <summary>Where the rulebook files are.</summary>
    public static string Folder { get; private set; } = "";

    private static UnityModManager.ModEntry.ModLogger _logger = null!;

    public static void Load(string modPath, UnityModManager.ModEntry.ModLogger logger)
    {
        // Built in too, so that there is always a rulebook to fall back to. A file with the same "name" replaces it.
        using (var stream = typeof(Rulebooks).Assembly.GetManifestResourceStream(DEFAULT_FILE)!)
        using (var reader = new StreamReader(stream))
            _builtIn = Rulebook.Parse(reader.ReadToEnd());

        Folder = Path.Combine(modPath, "Rulebooks");
        _logger = logger;
        ReadAll();
    }

    /// <summary>Reads every file of the folder again, so that added, removed and edited ones count without a restart.</summary>
    /// <returns>What happened, for the player.</returns>
    public static string Reload()
    {
        try
        {
            SignalStyle.Errors.Clear();
            ReadAll();
            return Broken.Count == 0
                ? "Rulebooks read again."
                : $"Rulebooks read again. {string.Join(" ", Broken.Values)}";
        }
        catch (Exception e)
        {
            _logger.LogException("Reading rulebooks", e);
            return $"Rulebooks could not be read: {e.Message}";
        }
    }

    private static void ReadAll()
    {
        foreach (var type in new[] { SignallingType.Route, SignallingType.None })
        {
            LoadCpl(Path.Combine(Folder, "BnOStyleHeads"), type, _logger);
            LoadPrr(Path.Combine(Folder, "PRRStyleHeads"), type, _logger);
        }

        ReadFolder();
    }

    /// <summary>
    /// Copies a file into the rulebooks folder, so that it can be chosen without a restart. One with an error is left out, and
    /// so is one that would replace another rulebook.
    /// </summary>
    /// <returns>What happened, for the player.</returns>
    public static string Add(string file)
    {
        try
        {
            if (!Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase)) return "A rulebook is a .json file.";

            var name = Rulebook.Parse(File.ReadAllText(file)).Name;
            Directory.CreateDirectory(Folder);
            var target = Path.GetFullPath(Path.Combine(Folder, Path.GetFileName(file)));

            if (!Path.GetFullPath(file).Equals(target, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(target) && NameIn(target) is { } old && !old.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return $"Not added: {Path.GetFileName(target)} is already there with the rulebook \"{old}\". Rename your file.";

                var other = Directory.GetFiles(Folder, "*.json")
                    .FirstOrDefault(f => !Path.GetFullPath(f).Equals(target, StringComparison.OrdinalIgnoreCase) && !IsLeftover(f) &&
                                         name.Equals(NameIn(f), StringComparison.OrdinalIgnoreCase));
                if (other != null) return $"Not added: {Path.GetFileName(other)} already has the name \"{name}\".";

                File.Copy(file, target, true);
            }

            ReadFolder();
            _logger.Log($"Rulebook {name} added from {file}.");
            return $"Added \"{name}\".";
        }
        catch (Exception e)
        {
            _logger.Error($"Rulebook {file} is not added. {e.Message}");
            return $"Not added: {e.Message}";
        }
    }

    /// <summary>The name of the rulebook in a file, or null if it cannot be used.</summary>
    private static string? NameIn(string file)
    {
        try
        {
            return Rulebook.Parse(File.ReadAllText(file)).Name;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Reads the rulebooks to choose from, again if they were read before.</summary>
    private static void ReadFolder()
    {
        var (folder, logger) = (Folder, _logger);
        Loaded.Clear();
        Broken.Clear();
        Loaded[DEFAULT] = _builtIn;

        // The mod's own file first, so that a copy of it which kept the name is the one reported.
        var files = (Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : [])
            .Where(file => !IsLeftover(file))
            .OrderBy(file => !IsDefault(file))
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
                // A broken default file is told of under the default's name, which the built-in one then stands in for.
                Broken[IsDefault(file) ? DEFAULT : Path.GetFileNameWithoutExtension(file)] = $"{Path.GetFileName(file)} has an error. {e.Message}";
                logger.Error($"Rulebook {file} is not used. {e.Message}");
            }
        }

        foreach (var rulebook in Loaded)
        {
            if (rulebook.Value.Warning() is { } warning) logger.Warning($"Rulebook {rulebook.Key}: {warning}");
            if (rulebook.Value.HasOldVariables)
                logger.Warning($"Rulebook {rulebook.Key}: signalPlacementVariables is ignored except absStates, the numbers are in SignalPlacement.json.");
        }

        Names = Loaded.Keys.Union(Broken.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool IsDefault(string file) => Path.GetFileName(file).Equals(DEFAULT_FILE, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether this is the default rulebook's file of an older version.</summary>
    private static bool IsLeftover(string file)
    {
        if (!Path.GetFileName(file).Equals(OLD_DEFAULT_FILE, StringComparison.OrdinalIgnoreCase)) return false;

        try
        {
            var name = (string?)JObject.Parse(File.ReadAllText(file))["name"];
            return DEFAULT.Equals(name, StringComparison.OrdinalIgnoreCase) || OLD_DEFAULT.Equals(name, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            // Not readable: it is reported like any other file.
            return false;
        }
    }

    /// <summary>
    /// The name to keep for a saved choice: the default's old name becomes its new one, unless a file of the player's own has it.
    /// </summary>
    public static string Renamed(string name) =>
        name.Equals(OLD_DEFAULT, StringComparison.OrdinalIgnoreCase) && !Loaded.ContainsKey(name) ? DEFAULT : name;

    /// <summary>The built-in B&amp;O file, or the one in the folder if it can be used.</summary>
    private static void LoadCpl(string folder, SignallingType type, UnityModManager.ModEntry.ModLogger logger) =>
        Cpl[type] = LoadOwn(folder, CplRulebook.FileName(type), "B&O", text => CplRulebook.Parse(text, type), logger);

    /// <summary>The same for PRR signals, whose files are rulebooks like any other.</summary>
    private static void LoadPrr(string folder, SignallingType type, UnityModManager.ModEntry.ModLogger logger) =>
        Prr[type] = LoadOwn(folder, $"PRRStyleHeads-{type}Signalling.json", "PRR", text =>
        {
            var rulebook = Rulebook.Parse(text, true);
            if (rulebook.Models(SignalGroup.ControlPoint).Contains(SignalType.Dwarf3))
                throw new FormatException("PRR signals have no dwarf3.");
            return rulebook.Type == type
                ? rulebook
                : throw new FormatException($"This file is for the signalType \"{type.ToString().ToLowerInvariant()}\".");
        }, logger);

    private static T LoadOwn<T>(string folder, string name, string style, Func<string, T> parse,
                                UnityModManager.ModEntry.ModLogger logger)
    {
        T builtIn;
        using (var stream = typeof(Rulebooks).Assembly.GetManifestResourceStream(name)!)
        using (var reader = new StreamReader(stream))
            builtIn = parse(reader.ReadToEnd());

        var file = Path.Combine(folder, name);
        if (!File.Exists(file)) return builtIn;

        try
        {
            return parse(File.ReadAllText(file));
        }
        catch (Exception e)
        {
            var error = $"{name} has an error, so {style} signals use the built-in one. {e.Message}";
            SignalStyle.Errors.Add(error);
            logger.Error(error);
            return builtIn;
        }
    }

    /// <summary>The B&amp;O aspects that go with a rulebook. There is no file for speed signalling yet.</summary>
    public static CplRulebook ColourPosition(Rulebook rulebook) => Cpl[OwnType(rulebook)];

    /// <summary>
    /// The rulebook with the aspects of intermediate signals: the given one, or the built-in one if it has none, as when another
    /// rulebook was picked after signals were placed.
    /// </summary>
    public static Rulebook Intermediates(Rulebook rulebook) => rulebook.HasAbs ? rulebook : _builtIn;

    /// <summary>The same for PRR signals.</summary>
    public static Rulebook PositionLight(Rulebook rulebook) => Prr[OwnType(rulebook)];

    private static SignallingType OwnType(Rulebook rulebook) =>
        rulebook.Type == SignallingType.None ? SignallingType.None : SignallingType.Route;

    /// <summary>Why the named rulebook is not the one in effect, or null if it is.</summary>
    public static string? Problem(string name)
    {
        // A broken default file leaves the built-in one, which is worth telling too.
        if (Broken.TryGetValue(name, out var error)) return $"{error} Signals show the built-in or default \"{DEFAULT}\" instead.";
        return Loaded.TryGetValue(name, out var rulebook)
            ? rulebook.Warning()
            : $"You do not have the rulebook \"{name}\", so signals show \"{DEFAULT}\". " +
              "Add its file with the Add button.";
    }

    /// <summary>The named rulebook, or the default one if we do not have it or cannot use it yet.</summary>
    public static Rulebook Get(string name)
    {
        if (Loaded.TryGetValue(name, out var rulebook) && rulebook.Usable) return rulebook;
        return Loaded[DEFAULT].Usable ? Loaded[DEFAULT] : _builtIn;
    }
}
