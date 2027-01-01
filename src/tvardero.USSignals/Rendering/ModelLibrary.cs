using UnityEngine;
using UnityEngine.Rendering;

namespace tvardero.USSignals.Rendering;

/// <summary>One renderer of a spawned model. <see cref="Lod" /> is -1 for parts that show at every distance.</summary>
internal sealed record SpawnedPart(string Name, string Material, int Lod, MeshRenderer Renderer);

internal sealed record SpawnedModel(GameObject Root, IReadOnlyList<SpawnedPart> Parts, IReadOnlyDictionary<string, Vector3> Mounts)
{
    public MeshRenderer Renderer(string name) => Parts.First(p => p.Name == name).Renderer;
}

/// <summary>Loads meshes and textures from the mod folder and builds materials for them.</summary>
internal sealed class ModelLibrary(string modPath)
{
    private const string EMISSION_COLOR = "_EmissionColor";

    private readonly Dictionary<string, ModelFile> _models = [];
    private readonly Dictionary<string, Material> _materials = [];

    /// <summary>The places a model has for other parts.</summary>
    public IReadOnlyDictionary<string, Vector3> Mounts(string name) => Load(name).Mounts;

    private ModelFile Load(string name)
    {
        if (!_models.TryGetValue(name, out var model))
            _models.Add(name, model = ModelFile.Load(Path.Combine(modPath, "Models", name + ".ussm")));
        return model;
    }

    public SpawnedModel Spawn(string name, Transform parent, Vector3 position = default)
    {
        var model = Load(name);

        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = position;

        var parts = new List<SpawnedPart>();
        foreach (var part in model.Parts)
        {
            var split = part.Name.LastIndexOf("_LOD", StringComparison.Ordinal);
            var partName = split < 0 ? part.Name : part.Name.Substring(0, split);
            var lod = split < 0 ? -1 : int.Parse(part.Name.Substring(split + 4));

            // Only the detailed level keeps the plain name, which the rust looks for.
            var child = new GameObject(lod > 0 ? part.Name : partName);
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GetMaterial(part.Material);
            parts.Add(new SpawnedPart(partName, part.Material, lod, renderer));
        }

        return new SpawnedModel(root, parts, model.Mounts);
    }

    public Material GetMaterial(string name)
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
                "SignalLens_Red" => new Color(0.21f, 0.004f, 0.004f),
                _ => new Color(0.05f, 0.06f, 0.07f), // lunar and searchlight lenses look dark when unlit
            };
            material.SetFloat("_Glossiness", 0.85f);
            // Fresnel rings: relief, and the same rings in the glow so that they show on a lit lens.
            material.SetTexture("_BumpMap", LoadTexture("LensFresnel_Normal", true));
            material.EnableKeyword("_NORMALMAP");
            var rings = LoadTexture("LensFresnel_Albedo", false);
            material.mainTexture = rings;
            material.SetTexture("_EmissionMap", rings);
            EnableEmission(material);
        }
        else if (name.StartsWith("SignalGlass_", StringComparison.Ordinal))
        {
            // Semaphore roundels. Opaque, and they glow when the lamp is behind them.
            material.color = name switch
            {
                "SignalGlass_Green" => new Color(0f, 0.2f, 0.11f),
                "SignalGlass_Yellow" => new Color(0.35f, 0.18f, 0f),
                "SignalGlass_Red" => new Color(0.28f, 0.005f, 0.005f),
                _ => new Color(0.1f, 0.15f, 0.35f),
            };
            material.SetFloat("_Glossiness", 0.85f);
            EnableEmission(material);
        }
        else if (name == "Rust")
        {
            // Standard shader in its Fade mode, for the soft see-through edges.
            material.mainTexture = LoadTexture("Rust_Albedo", false);
            material.mainTexture.wrapMode = TextureWrapMode.Clamp;
            material.SetFloat("_Glossiness", 0.08f);
            material.SetFloat("_Mode", 2f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (name is "SignalArmRed" or "SignWhite" or "SignYellow")
        {
            material.color = name switch
            {
                "SignalArmRed" => new Color(0.55f, 0.015f, 0.01f),
                "SignWhite" => new Color(0.8f, 0.8f, 0.78f),
                _ => new Color(0.85f, 0.55f, 0f),
            };
            material.SetFloat("_Glossiness", 0.35f);
        }
        else
        {
            material.mainTexture = LoadTexture(name + "_Albedo", false);
            material.SetTexture("_BumpMap", LoadTexture(name + "_Normal", true));
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", LoadTexture(name + "_MetallicSmoothness", true));
            material.EnableKeyword("_METALLICGLOSSMAP");
        }

        material.hideFlags = HideFlags.DontUnloadUnusedAsset;
        _materials.Add(name, material);
        return material;
    }

    private static void EnableEmission(Material material)
    {
        material.EnableKeyword("_EMISSION");
        material.SetColor(EMISSION_COLOR, Color.black);
    }

    private Texture2D LoadTexture(string name, bool linear)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
        texture.LoadImage(File.ReadAllBytes(Path.Combine(modPath, "Textures", name + ".png")));
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.anisoLevel = 4;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return texture;
    }
}
