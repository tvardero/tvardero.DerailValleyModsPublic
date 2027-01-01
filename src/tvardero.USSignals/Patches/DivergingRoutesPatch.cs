using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Placement;
using UnityModManagerNet;

namespace tvardero.USSignals.Patches;

/// <summary>
/// DV Signals takes a switch leg for the straight one only if its track is named exactly "[track through]", which the Double
/// Track mod's numbered names are not. This changes those comparisons to <see cref="Turnout.IsThrough" />, for every pack.
/// </summary>
internal sealed class DivergingRoutesPatch(string id, UnityModManager.ModEntry.ModLogger logger)
{
    private readonly Harmony _harmony = new(id);

    /// <summary>Whether DV Signals now tells straight from diverging the way this mod does.</summary>
    public static bool Patched { get; private set; }

    public void Install()
    {
        try
        {
            var extensions = Reflect.Find("Signals.Game.Extensions");
            var aspect = Reflect.Find("Signals.Game.Aspects.JunctionPathAspect");

            // All the places where DV Signals 1.1.3 compares the name. The last one is a local function of MeetsConditions.
            MethodBase[] methods =
            [
                extensions.GetMethod("IsSetToThrough", Reflect.STATIC)!,
                extensions.GetMethod("IsThroughTrack", Reflect.STATIC)!,
                aspect.GetMethods(Reflect.STATIC).Single(m => m.Name.Contains("g__CheckTrack")),
            ];

            var transpiler = new HarmonyMethod(typeof(DivergingRoutesPatch), nameof(CompareStart));
            foreach (var method in methods) _harmony.Patch(method, transpiler: transpiler);
            Patched = true;
        }
        catch (Exception e)
        {
            Uninstall();
            logger.LogException("Could not patch how DV Signals tells diverging routes, so it may show straight ones as diverging", e);
        }
    }

    public void Uninstall()
    {
        Patched = false;
        _harmony.UnpatchAll(_harmony.Id);
    }

    private static IEnumerable<CodeInstruction> CompareStart(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var replaced = 0;

        for (var i = 1; i < code.Count; i++)
        {
            if (code[i - 1].opcode != OpCodes.Ldstr || code[i - 1].operand as string != "[track through]") continue;
            if (code[i].opcode != OpCodes.Call || code[i].operand is not MethodInfo compare || compare.DeclaringType != typeof(string))
                continue;

            var with = compare.Name switch
            {
                "op_Equality" => nameof(IsThrough),
                "op_Inequality" => nameof(IsNotThrough),
                _ => null,
            };
            if (with == null) continue;

            code[i].operand = AccessTools.Method(typeof(DivergingRoutesPatch), with);
            replaced++;
        }

        return replaced > 0 ? code : throw new InvalidOperationException("The comparison to patch is not there");
    }

    // They take the two strings the comparisons had.
    private static bool IsThrough(string name, string _) => Turnout.IsThrough(name);

    private static bool IsNotThrough(string name, string _) => !Turnout.IsThrough(name);
}
