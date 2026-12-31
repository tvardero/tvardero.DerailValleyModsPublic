using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// The platforms of the Passenger Jobs mod, if it is there. They are read from its live station list, so its updates and custom
/// stations count. Checked against Passenger Jobs 5.3.1.
/// </summary>
internal static class PassengerJobs
{
    private const string MOD_ID = "PassengerJobs";

    /// <returns>
    /// The platforms as <see cref="Placement.SignalPlanner" /> takes them, separated by ";", which is also how a multiplayer host
    /// sends them. City platforms are track ids such as "HB-F1LP", rural stations are places "x,y,z". Empty without the mod.
    /// </returns>
    public static string Platforms(UnityModManager.ModEntry.ModLogger logger)
    {
        if (UnityModManager.FindMod(MOD_ID) is not { Active: true } mod) return "";

        try
        {
            var routes = mod.Assembly.GetType("PassengerJobs.Generation.RouteManager", true);
            var platforms = new List<string>();

            foreach (var station in Stations(routes, "CityStations"))
            foreach (var platform in (IEnumerable)station.Get("platforms")!)
                platforms.Add((string)platform.Get("id")!);

            foreach (var station in Stations(routes, "RuralStations"))
            {
                var at = (Vector3)station.Get("location")!;
                platforms.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", at.x, at.y, at.z));
            }

            logger.Log($"Passenger Jobs has {platforms.Count} platforms.");
            return string.Join(";", platforms);
        }
        catch (Exception e)
        {
            logger.LogException("Passenger Jobs platforms", e);
            return "";
        }
    }

    private static IEnumerable Stations(Type routes, string list) => (IEnumerable?)Reflect.GetStatic(routes, list) ?? Array.Empty<object>();
}
