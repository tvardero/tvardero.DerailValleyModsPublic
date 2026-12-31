using UnityEngine;

namespace tvardero.USSignals.Rendering;

internal sealed record SpawnedModel(
    GameObject Root,
    IReadOnlyDictionary<string, Renderer> Renderers,
    IReadOnlyDictionary<string, Vector3> Mounts);

/// <summary>Loads meshes and textures from the mod folder and builds materials for them.</summary>
internal sealed class ModelLibrary(string modPath)
{
    private const string EMISSION_COLOR = "_EmissionColor";

    private readonly Dictionary<string, ModelFile> _models = [];
    private readonly Dictionary<string, Material> _materials = [];
    private readonly MaterialPropertyBlock _properties = new();

    public SpawnedModel Spawn(string name, Transform parent)
    {
        if (!_models.TryGetValue(name, out var model))
            _models.Add(name, model = ModelFile.Load(Path.Combine(modPath, "Models", name + ".ussm")));

        var root = new GameObject(name);
        root.transform.SetParent(parent, false);

        var renderers = new Dictionary<string, Renderer>();
        foreach (var part in model.Parts)
        {
            var child = new GameObject(part.Name);
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(part.Material);
            renderers[part.Name] = renderer;
        }

        return new SpawnedModel(root, renderers, model.Mounts);
    }

    public void SetLit(Renderer lens, Lamp lamp, bool lit)
    {
        var color = lamp switch
        {
            Lamp.Green => new Color(0f, 1f, 0.68f),
            Lamp.Yellow => new Color(1f, 0.67f, 0f),
            _ => new Color(1f, 0.2f, 0.16f),
        };

        _properties.SetColor(EMISSION_COLOR, lit ? color * 2f : Color.black);
        lens.SetPropertyBlock(_properties);
    }

    private Material GetMaterial(string name)
    {
        if (_materials.TryGetValue(name, out var material)) return material;

        var shader = Shader.Find("Standard") ?? throw new InvalidOperationException("The Standard shader is not available");
        material = new Material(shader) { name = name };

        if (name.StartsWith("SignalLens_", StringComparison.Ordinal))
        {
            material.color = name switch
            {
                "SignalLens_Green" => new Color(0f, 0.19f, 0.1f),
                "SignalLens_Yellow" => new Color(0.26f, 0.13f, 0f),
                _ => new Color(0.21f, 0.004f, 0.004f),
            };
            material.SetFloat("_Glossiness", 0.85f);
            material.EnableKeyword("_EMISSION");
            material.SetColor(EMISSION_COLOR, Color.black);
        }
        else
        {
            material.mainTexture = LoadTexture(name + "_Albedo", false);
            material.SetTexture("_BumpMap", LoadTexture(name + "_Normal", true));
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", LoadTexture(name + "_MetallicSmoothness", true));
            material.EnableKeyword("_METALLICGLOSSMAP");
        }

        _materials.Add(name, material);
        return material;
    }

    private Texture2D LoadTexture(string name, bool linear)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
        texture.LoadImage(File.ReadAllBytes(Path.Combine(modPath, "Textures", name + ".png")));
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.anisoLevel = 4;
        return texture;
    }
}
