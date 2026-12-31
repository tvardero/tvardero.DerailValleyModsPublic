using System.Collections;
using System.Reflection;
using tvardero.USSignals.DvSignals;
using tvardero.USSignals.Rendering;
using UnityEngine;

namespace tvardero.USSignals.Hud;

/// <summary>
/// Shows the signal's name under its hover image, and the aspect's name beside the image. DV Signals rebuilds the list of what is
/// shown with every aspect change, so this puts the names back when they are gone.
/// </summary>
internal sealed class HudLabel : MonoBehaviour
{
    // The width of the name below the image, which the image and the aspect name share.
    private const float WIDTH = 260f;
    private const float GAP = 8f;

    private const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static Sprite? _blank;
    private static GameObject? _prefab;
    private static bool _failed;
    private static Type? _manager;

    public string Text = "";

    private Component? _hover;
    private SignalVisual? _visual;
    private IList? _shown;
    private object? _entry;

    private void LateUpdate()
    {
        if (_failed) return;

        try
        {
            // The name goes away with the rest of what is changed in DV Signals, see DvSignalsBridge.Active.
            if (!DvSignalsBridge.Active)
            {
                if (_entry != null && _shown != null && _hover != null && _shown.Contains(_entry))
                {
                    _shown.Remove(_entry);
                    Refresh(_hover);
                }

                _entry = null;
                return;
            }

            if (_hover == null)
            {
                _hover = GetComponent("SignalHover");
                if (_hover == null) return;
                _shown = null;
            }

            _shown ??= (IList?)_hover.Get("signTypes");
            if (_shown == null) return;

            var changed = ShowAspect();
            if (_entry != null && _shown.Contains(_entry))
            {
                if (changed) Refresh(_hover);
                return;
            }

            var type = _shown.GetType().GetGenericArguments()[0];
            _entry = Activator.CreateInstance(type);
            _entry.Set("prefab", Prefab(_hover));
            _entry.Set("text", Text);
            _shown.Add(_entry);
            Refresh(_hover);
        }
        catch (Exception e)
        {
            _failed = true;
            Debug.LogException(e);
        }
    }

    /// <summary>
    /// Writes the aspect on the element of this signal's image. It is the first of the mod's images: those of other signals that
    /// DV Signals lists along come after it.
    /// </summary>
    /// <returns>Whether anything on screen is now out of date.</returns>
    private bool ShowAspect()
    {
        if (_visual == null) _visual = GetComponent<SignalVisual>();

        for (var i = 0; i < _shown!.Count; i++)
        {
            var entry = _shown[i];
            if (entry.Get("prefab") is not GameObject prefab || !prefab.name.StartsWith(HudIcons.PREFIX, StringComparison.Ordinal))
                continue;

            var text = _visual.AspectName;
            if (entry.Get("text") as string == text) return false;

            PlaceBeside(prefab);
            entry.Set("text", text);
            _shown[i] = entry;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Moves the text of an image element off the image, into the empty room to its right. The element stays as wide as the image,
    /// so the panel is laid out as before.
    /// </summary>
    private static void PlaceBeside(GameObject element)
    {
        var root = (RectTransform)element.transform;
        var room = WIDTH - root.sizeDelta.x;

        foreach (var component in element.GetComponentsInChildren<Component>(true))
        {
            if (!Style(component, wrap: true, "TopRight")) continue;

            var rect = (RectTransform)component.transform;
            if (rect == root) continue;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(GAP, 0f);
            rect.offsetMax = new Vector2(room, 0f);
        }
    }

    /// <summary>Sets up a component if it is a text, which is only known at run time.</summary>
    private static bool Style(Component component, bool wrap, string alignment)
    {
        var type = component.GetType();
        if (type.GetProperty("enableAutoSizing") is not { } autoSize) return false;

        autoSize.SetValue(component, true);
        type.GetProperty("fontSizeMin")?.SetValue(component, 8f);
        type.GetProperty("fontSizeMax")?.SetValue(component, 28f);
        type.GetProperty("enableWordWrapping")?.SetValue(component, wrap);
        var aligned = type.GetProperty("alignment")!;
        aligned.SetValue(component, Enum.Parse(aligned.PropertyType, alignment));
        type.GetProperty("color")?.SetValue(component, Color.white);
        return true;
    }

    /// <summary>A copy of DV Signals' image element without the image, as wide as a name needs.</summary>
    private static GameObject Prefab(Component hover)
    {
        if (_prefab != null) return _prefab;

        if (_blank == null) _blank = Sprite.Create(new Texture2D(8, 8), new Rect(0, 0, 8, 8), Vector2.zero);
        // DV Signals sizes the element by the sprite, and this one stands in for a wide and low one.
        var prefab = (GameObject)hover.GetType().GetMethod("GetPrefabFromSprite", ANY)!.Invoke(hover, [_blank]);
        ((RectTransform)prefab.GetComponentInChildren<RectTransform>(true)).sizeDelta = new Vector2(WIDTH, 40f);

        foreach (var component in prefab.GetComponentsInChildren<Component>(true))
        {
            var type = component.GetType();
            if (type.Name == "Image") ((Behaviour)component).enabled = false;
            if (!Style(component, wrap: false, "Center")) continue;

            var rect = (RectTransform)component.transform;
            if (rect.gameObject == prefab) continue;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        return _prefab = prefab;
    }

    /// <summary>What is on screen only changes when pointed at anew, so do that if the player is pointing at this signal.</summary>
    private static void Refresh(Component hover)
    {
        var manager = _manager ??= Reflect.FindByName("NonVRHoverManager");
        var instance = manager == null ? null : Reflect.GetStatic(manager, "Instance");
        var current = instance?.Get("CurrentlyHovered");
        if (current == null || !ReferenceEquals(current.Get("Item2"), hover)) return;

        hover.GetType().GetMethod("Unhovered", ANY)?.Invoke(hover, null);
        hover.GetType().GetMethod("Hovered", ANY)?.Invoke(hover, [false, false]);
    }
}
