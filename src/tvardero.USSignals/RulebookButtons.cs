using System.Diagnostics;
using tvardero.USSignals.Rendering;
using UnityEngine;

namespace tvardero.USSignals;

/// <summary>The "Add", "Refresh" and "Open folder" buttons for rulebooks in the mod's settings.</summary>
internal sealed class RulebookButtons
{
    /// <summary>The picker while it is open. It has its own thread, so that the game goes on.</summary>
    private Thread? _picker;

    private string? _picked;
    private string? _failed;
    private string _result = "";
    private bool _refresh;

    public void Draw()
    {
        // What is drawn may only change between frames, at the layout pass.
        if (Event.current.type == EventType.Layout)
        {
            if (_picker is { IsAlive: false }) Finish();
            if (_refresh) Refresh();
        }

        GUILayout.BeginHorizontal();
        GUILayout.Space(204);
        var enabled = GUI.enabled;
        GUI.enabled = enabled && _picker == null;
        if (GUILayout.Button("Add", GUILayout.Width(100))) Pick();
        GUI.enabled = enabled;
        if (GUILayout.Button("Refresh", GUILayout.Width(100))) _refresh = true;
        if (GUILayout.Button("Open folder", GUILayout.Width(120))) OpenFolder();
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        if (_result.Length > 0) GUILayout.Label(_result);
    }

    private void Pick()
    {
        (_picked, _failed, _result) = (null, null, "");
        _picker = new Thread(() =>
        {
            try
            {
                _picked = FileDialog.Open(Path.Combine(Rulebooks.Folder, ".."), "json");
            }
            catch (Exception e)
            {
                _failed = e.Message;
            }
        }) { IsBackground = true };
        // Windows dialogs need a single-threaded apartment.
        _picker.SetApartmentState(ApartmentState.STA);
        _picker.Start();
    }

    private void Finish()
    {
        _picker = null;
        if (_failed != null) _result = $"The file picker did not open: {_failed} Use Open folder and copy the file there.";
        else if (_picked != null)
        {
            _result = Rulebooks.Add(_picked);
            SignalVisual.RebuildAll();
        }
    }

    private void Refresh()
    {
        _refresh = false;
        _result = Rulebooks.Reload();
        SignalVisual.RebuildAll(true);
    }

    private void OpenFolder()
    {
        try
        {
            var folder = Path.GetFullPath(Rulebooks.Folder);
            Directory.CreateDirectory(folder);
            Process.Start("explorer.exe", $"\"{folder}\"");
            _result = "After changing files in the folder, press Refresh.";
        }
        catch (Exception e)
        {
            _result = $"Could not open {Rulebooks.Folder}: {e.Message}";
        }
    }
}
