using System.Reflection;
using UnityEngine;
using UnityModManagerNet;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// The game's DE2 headlight glare, which DV Signals and PL Signals also copy for their lamps. Its shader copes with fog.
/// Found by reflection, so that compiling needs no game assemblies.
/// </summary>
internal sealed class GameGlare(UnityModManager.ModEntry.ModLogger logger)
{
    private const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    private Renderer? _template;
    private Material? _material;
    private bool _warned;

    /// <summary>Creates a disabled glare under <paramref name="parent" />, or returns null if the game's glare is not found.</summary>
    public Renderer? Create(Transform parent)
    {
        try
        {
            if (_template == null) FindTemplate();

            var glare = Object.Instantiate(_template!, parent);
            glare.transform.localPosition = Vector3.zero;
            glare.transform.localRotation = Quaternion.identity;
            glare.transform.localScale = Vector3.one;
            glare.gameObject.SetActive(true);
            glare.sharedMaterial = _material;
            glare.enabled = false;
            return glare;
        }
        catch (Exception e)
        {
            if (!_warned) logger.LogException("Lamp glare is not available", e);
            _warned = true;
            return null;
        }
    }

    private void FindTemplate()
    {
        var globals = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("DV.Globals")).FirstOrDefault(t => t != null)
                      ?? throw new MissingMemberException("DV.Globals");
        var types = Member(Member(globals, null, "G"), "Types");

        var find = types.GetType()
                       .GetMethods(ANY)
                       .First(m => m.Name == "TryGetLivery" && m.GetParameters() is [var id, _] && id.ParameterType == typeof(string));
        object?[] arguments = ["LocoDE2", null];
        find.Invoke(types, arguments);
        var livery = arguments[1] ?? throw new MissingMemberException("Livery LocoDE2");

        var interior = (GameObject)Member(livery, "interiorPrefab");
        _template = interior.transform.Find("DashCluster/HeadlightsFront/L_Headlights/glare").GetComponent<Renderer>();

        // Values DV Signals sets on its copy of the material.
        _material = new Material(_template.sharedMaterial);
        _material.SetFloat("_FadeoutPower", 2.2f);
        _material.SetFloat("_LightAtten", 0.7f);
        _material.SetFloat("_MaxAtten", 0.8f);
        logger.Log($"Lamp glare uses shader {_material.shader.name}");
    }

    private static object Member(object instance, string name) => Member(instance.GetType(), instance, name);

    private static object Member(Type type, object? instance, string name)
    {
        for (var t = type; t != null; t = t.BaseType)
        {
            var value = t.GetProperty(name, ANY | BindingFlags.DeclaredOnly)?.GetValue(instance)
                        ?? t.GetField(name, ANY | BindingFlags.DeclaredOnly)?.GetValue(instance);
            if (value != null) return value;
        }

        throw new MissingMemberException(type.FullName, name);
    }
}
