using UnityEngine;
using UnityEngine.Rendering;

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
        _lens.shadowCastingMode = ShadowCastingMode.Off; // must not block its own light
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
            _glare.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Short range light in front of the lens, for the reflection inside the hood. Its shadows keep it from shining
        // through the head. It stays more than the shadow near plane (0.1 m) away from the head, or the head casts none.
        _glow = AddLight("Glow", center + Vector3.forward * 0.12f);
        _glow.type = LightType.Point;
        _glow.range = 0.35f;
        _glow.shadows = LightShadows.Hard;
        _glow.shadowNearPlane = 0.1f;
        _glow.shadowBias = 0.005f;
        _glow.shadowNormalBias = 0f;
        _glow.renderMode = LightRenderMode.ForcePixel;

        _spot = AddLight("Spot", center + Vector3.forward * 0.1f);
        _spot.type = LightType.Spot;
        _spot.spotAngle = 60f;
        _spot.range = 25f;
    }

    public void Set(bool lit, Settings settings, Vector3? eye)
    {
        _properties.SetColor(EMISSION_COLOR, lit ? _color * settings.LensIntensity : Color.black);
        _lens.SetPropertyBlock(_properties);

        var toEye = (eye ?? _lens.transform.position) - _glow.transform.position;
        var distance = toEye.magnitude;

        if (_glare != null)
        {
            // Full when looking straight into the lamp, dropping quickly with the angle, gone at 90 degrees.
            var angle = eye == null ? 0f : Vector3.Angle(_lens.transform.forward, toEye);
            var strength = Mathf.Pow(Mathf.Clamp01(1f - angle / 90f), settings.GlareFalloff);

            _glare.enabled = lit && settings.GlareSize > 0f && strength > 0.001f;
            _glare.transform.localScale = Vector3.one * settings.GlareSize;
            _tint.SetColor(TINT_COLOR, _color * strength);
            _glare.SetPropertyBlock(_tint);
        }

        // The hood light and its shadows are only worth their cost up close. Fade over the last fifth of the distance.
        var near = Mathf.Clamp01((settings.HoodDistance - distance) / (settings.HoodDistance * 0.2f));

        var cast = lit && settings.Spotlights;
        _glow.enabled = cast && settings.HoodReflection > 0f && near > 0f;
        _spot.enabled = cast && settings.CastStrength > 0f;
        _glow.intensity = settings.HoodReflection * near;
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
