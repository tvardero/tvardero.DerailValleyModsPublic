using Newtonsoft.Json;
using tvardero.USSignals.Placement;

namespace tvardero.USSignals;

/// <summary>The placement variables as the text that multiplayer sends.</summary>
internal static class SignalPlacementText
{
    public static string Write(SignalPlacementVariables variables) => JsonConvert.SerializeObject(variables);

    /// <returns>Null for no text, as before the host has placed signals.</returns>
    public static SignalPlacementVariables? Read(string? text) =>
        string.IsNullOrEmpty(text) ? null : JsonConvert.DeserializeObject<SignalPlacementVariables>(text!);
}
