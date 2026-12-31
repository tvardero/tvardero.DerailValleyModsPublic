using System.Collections;
using System.Reflection;
using tvardero.USSignals.DvSignals;
using UnityEngine;

namespace tvardero.USSignals.Hud;

/// <summary>
/// Shows the signal's name next to its hover image. DV Signals rebuilds the list of what is shown with every aspect change, so this
/// puts the name back when it is gone.
/// </summary>
internal sealed class HudLabel : MonoBehaviour
{
    private const BindingFlags ANY = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static Sprite? _blank;
    private static GameObject? _prefab;
    private static bool _failed;
    private static Type? _manager;

    public string Text = "";

    private Component? _hover;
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
            if (_shown == null || (_entry != null && _shown.Contains(_entry))) return;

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

    /// <summary>A copy of DV Signals' image element without the image, as wide as a name needs.</summary>
    private static GameObject Prefab(Component hover)
    {
        if (_prefab != null) return _prefab;

        if (_blank == null) _blank = Sprite.Create(new Texture2D(8, 8), new Rect(0, 0, 8, 8), Vector2.zero);
        // DV Signals sizes the element by the sprite, and this one stands in for a wide and low one.
        var prefab = (GameObject)hover.GetType().GetMethod("GetPrefabFromSprite", ANY)!.Invoke(hover, [_blank]);
        ((RectTransform)prefab.GetComponentInChildren<RectTransform>(true)).sizeDelta = new Vector2(260f, 40f);

        foreach (var component in prefab.GetComponentsInChildren<Component>(true))
        {
            var type = component.GetType();
            if (type.Name == "Image") ((Behaviour)component).enabled = false;
            if (type.GetProperty("enableAutoSizing") is not { } autoSize) continue;

            autoSize.SetValue(component, true);
            type.GetProperty("fontSizeMin")?.SetValue(component, 8f);
            type.GetProperty("fontSizeMax")?.SetValue(component, 28f);
            type.GetProperty("enableWordWrapping")?.SetValue(component, false);
            var alignment = type.GetProperty("alignment")!;
            alignment.SetValue(component, Enum.Parse(alignment.PropertyType, "Center"));
            type.GetProperty("color")?.SetValue(component, Color.white);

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
