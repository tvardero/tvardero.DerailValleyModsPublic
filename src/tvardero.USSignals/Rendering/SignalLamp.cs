using UnityEngine;

namespace tvardero.USSignals.Rendering;

/// <summary>One lamp: the glowing lens, its glare, and the light it casts on the head, the hood and the track.</summary>
internal sealed class SignalLamp
{
    private const string EMISSION_COLOR = "_EmissionColor";
    private const string TINT_COLOR = "_TintColor";

    private readonly MeshRenderer _lens;
    private readonly Color _color;
    private readonly Light _glow;
    private readonly Light _spot;
    private readonly Renderer? _glare;
    private readonly MaterialPropertyBlock _properties = new();
    private readonly MaterialPropertyBlock _tint = new();

    public SignalLamp(MeshRenderer lens, Lamp lamp, GameGlare glare)
    {
        _lens = lens;
        _color = lamp switch
        {
            Lamp.Green => new Color(0f, 1f, 0.68f),
            Lamp.Yellow => new Color(1f, 0.67f, 0f),
            _ => new Color(1f, 0.2f, 0.16f),
        };

        // The lens mesh is offset from its object's origin, so take the position from its bounds. +Z is the lit face.
        var center = lens.GetComponent<MeshFilter>().sharedMesh.bounds.center;

        _glare = glare.Create(lens.transform);
        if (_glare != null)
        {
            _glare.transform.localPosition = center + Vector3.forward * 0.02f;
            _tint.SetColor(TINT_COLOR, _color);
        }

        // Short range light just in front of the lens, for the reflection inside the hood.
        _glow = AddLight("Glow", center + Vector3.forward * 0.08f);
        _glow.type = LightType.Point;
        _glow.range = 0.35f;

        _spot = AddLight("Spot", center + Vector3.forward * 0.1f);
        _spot.type = LightType.Spot;
        _spot.spotAngle = 60f;
        _spot.range = 25f;
    }

    public void Set(bool lit, Settings settings)
    {
        _properties.SetColor(EMISSION_COLOR, lit ? _color * settings.LensBrightness : Color.black);
        _lens.SetPropertyBlock(_properties);

        if (_glare != null)
        {
            _glare.enabled = lit && settings.GlareSize > 0f;
            _glare.transform.localScale = Vector3.one * settings.GlareSize;
            _glare.SetPropertyBlock(_tint);
        }

        var cast = lit && settings.Spotlights;
        _glow.enabled = cast && settings.HoodReflection > 0f;
        _spot.enabled = cast && settings.CastStrength > 0f;
        _glow.intensity = settings.HoodReflection;
        _spot.intensity = settings.CastStrength;
    }

    private Light AddLight(string name, Vector3 position)
    {
        var child = new GameObject(name);
        child.transform.SetParent(_lens.transform, false);
        child.transform.localPosition = position;

        var light = child.AddComponent<Light>();
        light.color = _color;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }
}
