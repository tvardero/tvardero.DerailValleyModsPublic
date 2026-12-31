using UnityEngine;
using UnityEngine.Rendering;

namespace tvardero.USSignals.Rendering;

/// <summary>
/// One lamp: the glowing lens, its glare, and the light it casts on the head, the hood and the track. It warms up and cools
/// down like a filament instead of switching at once.
/// </summary>
internal sealed class SignalLamp
{
    private const string EMISSION_COLOR = "_EmissionColor";
    private const string TINT_COLOR = "_TintColor";
    private const float RISE_TIME = 0.15f;
    private const float FALL_TIME = 0.22f;

    private readonly Transform _transform;
    private readonly MeshRenderer? _lens;
    private readonly Vector3 _center;
    private readonly Renderer? _glare;
    private readonly MaterialPropertyBlock _properties = new();
    private readonly MaterialPropertyBlock _tint = new();

    // Created when the camera first gets close: there are far too many lamps in the world to give each one its lights.
    private Light? _glow;
    private Light? _spot;
    private bool _dark;

    public Color Colour;

    /// <summary>Set by a style that switches between the lamps of a group.</summary>
    public bool Wanted;

    /// <summary>Whether the lamp should be lit. <see cref="Level" /> follows it.</summary>
    public bool On;

    public float Level { get; private set; }

    /// <param name="lens">Mesh that glows. Null when something else covers the lamp, such as a semaphore roundel.</param>
    /// <param name="center">Centre of the lit face, in the space of <paramref name="transform" />. +Z is the lit face.</param>
    public SignalLamp(Transform transform, MeshRenderer? lens, Vector3 center, Color colour, GameGlare glare)
    {
        _transform = transform;
        _lens = lens;
        _center = center;
        Colour = colour;

        _glare = glare.Create(transform);
        if (_glare != null)
        {
            _glare.transform.localPosition = center + Vector3.forward * 0.02f;
            _glare.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    public static SignalLamp ForLens(MeshRenderer lens, Color colour, GameGlare glare)
    {
        lens.shadowCastingMode = ShadowCastingMode.Off; // must not block its own light
        // The lens mesh is offset from its object's origin, so take the position from its bounds.
        return new SignalLamp(lens.transform, lens, lens.GetComponent<MeshFilter>().sharedMesh.bounds.center, colour, glare);
    }

    public void Tick(float deltaTime, Settings settings, Vector3 eye)
    {
        Level = Mathf.MoveTowards(Level, On ? 1f : 0f, deltaTime / (On ? RISE_TIME : FALL_TIME));

        var lit = Level > 0f;
        if (!lit && _dark) return;
        _dark = !lit;

        if (_lens != null)
        {
            _properties.SetColor(EMISSION_COLOR, lit ? Colour * (Tuning.LENS_BRIGHTNESS * Level) : Color.black);
            _lens.SetPropertyBlock(_properties);
        }

        var toEye = eye - _transform.TransformPoint(_center);
        var distance = toEye.magnitude;

        if (_glare != null)
        {
            // Full when looking straight into the lamp, dropping quickly with the angle, gone at 90 degrees.
            var angle = Vector3.Angle(_transform.forward, toEye);
            var strength = Mathf.Pow(Mathf.Clamp01(1f - angle / 90f), Tuning.GLARE_FALLOFF) * Level;

            _glare.enabled = lit && strength > 0.001f;
            _glare.transform.localScale = Vector3.one * Tuning.GLARE_SIZE;
            _tint.SetColor(TINT_COLOR, Colour * strength);
            _glare.SetPropertyBlock(_tint);
        }

        // The hood light and its shadows are only worth their cost up close. Fade over the last fifth of the distance.
        var near = Mathf.Clamp01((Tuning.HOOD_DISTANCE - distance) / (Tuning.HOOD_DISTANCE * 0.2f));
        var cast = lit && settings.Spotlights;

        if (cast && near > 0f) _glow ??= CreateGlow();
        if (_glow != null)
        {
            _glow.enabled = cast && near > 0f;
            _glow.color = Colour;
            _glow.intensity = Tuning.HOOD_REFLECTION * Tuning.HOOD_PAINT_COMPENSATION * near * Level;
        }

        var spot = cast && distance < Tuning.SPOTLIGHT_DISTANCE;
        if (spot) _spot ??= CreateSpot();
        if (_spot == null) return;
        _spot.enabled = spot;
        _spot.color = Colour;
        _spot.intensity = Tuning.LAMP_STRENGTH * Level;
    }

    /// <summary>
    /// Short range light in front of the lens, for the reflection inside the hood. Its shadows keep it from shining through the
    /// head. It stays more than the shadow near plane (0.1 m) away from the head, or the head casts none.
    /// </summary>
    private Light CreateGlow()
    {
        var light = AddLight("Glow", _center + Vector3.forward * 0.12f);
        light.type = LightType.Point;
        light.range = 0.35f;
        light.shadows = LightShadows.Hard;
        light.shadowNearPlane = 0.1f;
        light.shadowBias = 0.005f;
        light.shadowNormalBias = 0f;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    private Light CreateSpot()
    {
        var light = AddLight("Spot", _center + Vector3.forward * 0.1f);
        light.type = LightType.Spot;
        light.spotAngle = 60f;
        light.range = 25f;
        return light;
    }

    private Light AddLight(string name, Vector3 position)
    {
        var child = new GameObject(name);
        child.transform.SetParent(_transform, false);
        child.transform.localPosition = position;

        var light = child.AddComponent<Light>();
        light.shadows = LightShadows.None;
        return light;
    }
}
