using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using tvardero.USSignals.Placement;
using tvardero.USSignals.Rendering;
using UnityModManagerNet;

namespace tvardero.USSignals;

/// <summary>
/// The placement variables in SignalPlacement.json in the mod's folder, which may have // comments. The release does not hold
/// the file, so that an update keeps the player's numbers: it is written from the copy in the DLL when it is not there.
/// </summary>
internal static class SignalPlacementFile
{
    private const string FILE = "SignalPlacement.json";

    private static string _path = "";
    private static UnityModManager.ModEntry.ModLogger _logger = null!;
    private static string? _error;

    public static void Setup(string modPath, UnityModManager.ModEntry.ModLogger logger)
    {
        _path = Path.Combine(modPath, FILE);
        _logger = logger;
        // So that it is there to edit before the first save is loaded.
        Read();
    }

    /// <summary>These numbers with what the rulebook decides of placement.</summary>
    public static SignalPlacementVariables For(this SignalPlacementVariables variables, Rulebook rulebook) =>
        variables with { Intermediates = rulebook.HasAbs, AbsStates = rulebook.AbsStates };

    /// <summary>The numbers of the file, with the default for each it lacks, and all defaults if it has an error.</summary>
    public static SignalPlacementVariables Read()
    {
        string builtIn;
        using (var stream = typeof(SignalPlacementFile).Assembly.GetManifestResourceStream(FILE)!)
        using (var reader = new StreamReader(stream))
            builtIn = reader.ReadToEnd();

        var defaults = Parse(builtIn, new SignalPlacementVariables());
        if (_error != null) SignalStyle.Errors.Remove(_error);
        _error = null;

        try
        {
            if (File.Exists(_path)) return Parse(File.ReadAllText(_path), defaults);
            File.WriteAllText(_path, builtIn);
        }
        catch (Exception e)
        {
            _error = $"{FILE} has an error, so signals are placed with the default numbers. {e.Message}";
            SignalStyle.Errors.Add(_error);
            _logger.Error(_error);
        }

        return defaults;
    }

    /// <exception cref="JsonReaderException">The text is not JSON.</exception>
    /// <exception cref="FormatException">A name is unknown or a value cannot be used.</exception>
    internal static SignalPlacementVariables Parse(string text, SignalPlacementVariables defaults)
    {
        var set = JObject.Parse(text);
        var properties = typeof(SignalPlacementVariables).GetProperties()
                                                         .Where(p => p.CanWrite
                                                                     && p.Name is not (nameof(SignalPlacementVariables.Intermediates)
                                                                                       or nameof(SignalPlacementVariables.AbsStates)))
                                                         .ToDictionary(p => Key(p.Name));
        Rulebook.OnlyKeys(set, properties.Keys.Concat(SignalPlacementVariables.Retired).ToArray());

        var variables = defaults with { };
        foreach (var entry in set.Properties())
        {
            if (!properties.TryGetValue(entry.Name, out var property)) continue;
            var whole = property.PropertyType == typeof(int);
            var number = entry.Value.Type == JTokenType.Integer || (!whole && entry.Value.Type == JTokenType.Float)
                ? (double)entry.Value
                : 0.0;
            if (number <= 0.0) throw Rulebook.Error(entry.Value, $"expected a {(whole ? "whole number" : "number")} above zero");
            property.SetValue(variables, Convert.ChangeType(number, property.PropertyType));
        }

        return variables.MinDistantDistance <= variables.MaxDistantDistance
            ? variables
            : throw Rulebook.Error(set, $"{Key(nameof(variables.MinDistantDistance))} ({variables.MinDistantDistance}) is above "
                                        + $"{Key(nameof(variables.MaxDistantDistance))} ({variables.MaxDistantDistance})");

        static string Key(string property) => char.ToLowerInvariant(property[0]) + property.Substring(1);
    }
}
