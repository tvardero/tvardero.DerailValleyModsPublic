using System.Collections;
using System.Reflection;
using Signals.Common;
using tvardero.USSignals.Placement;
using UnityEngine;

namespace tvardero.USSignals.DvSignals;

/// <summary>What an intermediate signal shows.</summary>
internal enum BlockState
{
    Clear,
    AdvanceApproach,
    ApproachDiverging,
    AdvanceApproachDiverging,
    ApproachRestricting,
    AdvanceApproachRestricting,
    Approach,
    Stop,
}

/// <summary>
/// The blocks of the open line and what is in them. A block is occupied while a bogie is in it. A train that last moved against a
/// stretch's direction holds every signal behind it at stop, as the two directions share their blocks.
/// </summary>
internal sealed class AbsBlocks
{
    /// <summary>The ids of the aspects that show a state.</summary>
    public const string STOP = "ABS_STOP", DIVERGING = "ABS_APPROACH_DIVERGING", APPROACH = "APPROACH", ADVANCE = "ABS_ADVANCE",
        ADVANCE_DIVERGING = "ABS_ADVANCE_APPROACH_DIVERGING",
        RESTRICTING = "ABS_APPROACH_RESTRICTING", ADVANCE_RESTRICTING = "ABS_ADVANCE_APPROACH_RESTRICTING";

    private const float REFRESH = 0.5f;

    /// <summary>A bogie has to move this far before its direction counts.</summary>
    private const double MOVED = 1.0;

    /// <summary>The trains on one line.</summary>
    private sealed class Line
    {
        public float ReadAt = float.NegativeInfinity;
        public List<(double At, bool Opposing)> Bogies = [];
        public Dictionary<Component, (double At, bool Opposing)> Last = [];
    }

    private readonly WorldTracks _world;
    private readonly List<object> _controllers;
    private readonly List<PlannedLine> _lines;
    private readonly List<AbsMarker[]> _markers;
    private readonly int _states;
    private readonly Line[] _trains;

    /// <summary>The lines with intermediate signals over each of the game's tracks.</summary>
    private readonly Dictionary<(object Track, bool Forward), List<(int Line, LineSegment Segment)>> _tracks = [];

    /// <summary>The distance from the start of a track to each of its points, and where the track stood when they were read.</summary>
    private readonly Dictionary<object, (Point3[] Points, double[] Along, Vector3 Moved)> _shapes = [];

    private static MethodInfo? _bogies;

    public AbsBlocks(WorldTracks world, List<object> controllers, List<PlannedLine> lines, List<AbsMarker[]> markers, int states)
    {
        (_world, _controllers, _lines, _markers, _states) = (world, controllers, lines, markers, states);
        _trains = lines.Select(_ => new Line()).ToArray();

        for (var l = 0; l < lines.Count; l++)
        foreach (var segment in lines[l].Segments)
        {
            var track = world.Tracks[segment.Track];
            if (!_tracks.TryGetValue((track, segment.Forward), out var list)) _tracks[(track, segment.Forward)] = list = [];
            list.Add((l, segment));

            var points = world.Layout.Tracks[segment.Track].Points;
            var along = new double[points.Length];
            for (var i = 1; i < points.Length; i++) along[i] = along[i - 1] + TrackLayout.Distance(points[i - 1], points[i]);
            _shapes[track] = (points, along, ((Component)track).transform.position);
        }
    }

    /// <summary>What intermediate signal <paramref name="index" /> of a line shows.</summary>
    public BlockState State(int line, int index)
    {
        var signals = _lines[line].Signals;
        var trains = Read(line);
        var start = signals[index].At;
        var end = index + 1 < signals.Count ? signals[index + 1].At : _lines[line].Length;

        if (trains.Bogies.Any(b => b.At >= start && (b.At < end || b.Opposing))) return BlockState.Stop;

        if (index + 1 == signals.Count)
        {
            return Home(_lines[line].Home) switch
            {
                Indication.Stop => BlockState.Approach,
                Indication.Restricting => BlockState.ApproachRestricting,
                Indication.ApproachRestricting => BlockState.AdvanceApproachRestricting,
                Indication.DivergingClear => BlockState.ApproachDiverging,
                Indication.ApproachDiverging => BlockState.AdvanceApproachDiverging,
                Indication.Approach when _states == 4 => BlockState.AdvanceApproach,
                _ => BlockState.Clear,
            };
        }

        return State(line, index + 1) switch
        {
            BlockState.Stop => BlockState.Approach,
            BlockState.Approach when _states == 4 => BlockState.AdvanceApproach,
            BlockState.ApproachDiverging => BlockState.AdvanceApproachDiverging,
            BlockState.ApproachRestricting => BlockState.AdvanceApproachRestricting,
            _ => BlockState.Clear,
        };
    }

    /// <summary>What the signal at the end of a line asks of a train: to stop, to restrict, approach restricting, a diverging route,
    /// approach diverging, approach, or to go on.</summary>
    private Indication Home(int signal)
    {
        var controller = _controllers[signal];
        // A home far from the player is not updated by itself.
        controller.GetType().GetMethod("RequestUpdate", Reflect.INSTANCE)!.Invoke(controller, [1]);

        var shown = controller.Get("GetControllerSignal")?.Get("CurrentAspect")?.Get("Id") as string;
        if (shown == null || shown.StartsWith("STOP", StringComparison.Ordinal)) return Indication.Stop;
        if (shown == "RESTRICTING") return Indication.Restricting;
        if (shown == "APPROACH_RESTRICTING") return Indication.ApproachRestricting;
        if (shown.StartsWith("DIVERGING", StringComparison.Ordinal)) return Indication.DivergingClear;
        if (shown == "APPROACH_DIVERGING") return Indication.ApproachDiverging;
        return shown == APPROACH ? Indication.Approach : Indication.Clear;
    }

    /// <summary>A controlled signal whose route runs onto a line with intermediate signals.</summary>
    /// <param name="Occupied">Whether anything is between it and the first of them.</param>
    /// <param name="Next">What that one shows.</param>
    internal readonly record struct Entry(bool Occupied, BlockState Next);

    /// <returns>Null if the block of the signal reaches no such line.</returns>
    public Entry? EntryOf(object signal)
    {
        if (signal.Get("Block")?.Get("Tracks") is not Array tracks || tracks.Length == 0) return null;

        var passed = new List<object>();
        foreach (var info in tracks)
        {
            var track = info.Get("Track")!;
            var forward = info.Get("Direction")!.ToString() == "Out";

            if (_tracks.TryGetValue((track, forward), out var lines))
            {
                // On the track the signal's block starts with, only a line that goes on past the signal is ahead of it.
                var behind = passed.Count > 0 ? 0.0 : Behind(signal, track, forward);
                foreach (var (line, segment) in lines)
                {
                    if (_lines[line].Signals[0].At - segment.Offset <= behind) continue;

                    var trains = Read(line);
                    var first = _lines[line].Signals[0].At;
                    var occupied = passed.Any(HasBogies) || trains.Bogies.Any(b => b.At < first || b.Opposing);
                    return new Entry(occupied, State(line, 0));
                }
            }

            passed.Add(track);
        }

        return null;
    }

    /// <summary>How far into a track a signal stands, if it stands beside that track.</summary>
    private double Behind(object signal, object track, bool forward)
    {
        if (signal.Get("Controller")?.Get("PlacementInfo") is not { } placement || !ReferenceEquals(placement.Get("Track"), track))
            return 0.0;

        var along = _shapes[track].Along;
        var at = along[Math.Min(Math.Max(Convert.ToInt32(placement.Get("PointIndex")), 0), along.Length - 1)];
        return forward ? at : along[along.Length - 1] - at;
    }

    private Line Read(int line)
    {
        var trains = _trains[line];
        if (Time.time - trains.ReadAt < REFRESH) return trains;
        trains.ReadAt = Time.time;

        var bogies = new List<(double, bool)>();
        var last = new Dictionary<Component, (double At, bool Opposing)>();

        foreach (var segment in _lines[line].Segments)
        {
            var track = _world.Tracks[segment.Track];
            foreach (var bogie in Bogies(track))
            {
                var at = segment.Offset + Along(track, bogie.transform.position, segment.Forward);
                if (at < 0.0 || at > _lines[line].Length) continue;

                // Where it was when its direction was last told.
                var (from, opposing) = trains.Last.TryGetValue(bogie, out var seen) ? seen : (at, false);
                if (Math.Abs(at - from) >= MOVED) (from, opposing) = (at, at < from);
                last[bogie] = (from, opposing);
                bogies.Add((at, opposing));
            }
        }

        (trains.Bogies, trains.Last) = (bogies, last);
        return trains;
    }

    /// <summary>How far along a track, in the direction given, the point nearest to a place is.</summary>
    private double Along(object track, Vector3 place, bool forward)
    {
        var (points, along, moved) = _shapes[track];
        // The game shifts the whole world as the player travels.
        var shift = ((Component)track).transform.position - moved;
        var (x, z) = (place.x - shift.x, place.z - shift.z);

        var nearest = 0;
        var distance = double.MaxValue;
        for (var i = 0; i < points.Length; i++)
        {
            var (dx, dz) = (points[i].X - x, points[i].Z - z);
            if (dx * dx + dz * dz < distance) (nearest, distance) = (i, dx * dx + dz * dz);
        }

        return forward ? along[nearest] : along[along.Length - 1] - along[nearest];
    }

    private static bool HasBogies(object track) => Bogies(track).Any();

    /// <summary>The bogies on a track, which the game or DV Signals tells with a method or an extension of this name.</summary>
    private static IEnumerable<Component> Bogies(object track)
    {
        const string NAME = "BogiesOnTrack";
        var type = track.GetType();
        _bogies ??= type.GetMethod(NAME, Reflect.INSTANCE, null, Type.EmptyTypes, null)
                    ?? AppDomain.CurrentDomain.GetAssemblies()
                                .Where(a => a.GetName().Name.StartsWith("DV") || a.GetName().Name.StartsWith("Assembly-CSharp")
                                                                             || a.GetName().Name.StartsWith("Signals"))
                                .SelectMany(a => a.GetTypes())
                                .SelectMany(t => t.GetMethods(Reflect.STATIC))
                                .First(m => m.Name == NAME && m.GetParameters() is [var only] && only.ParameterType == type);

        var found = _bogies.IsStatic ? _bogies.Invoke(null, [track]) : _bogies.Invoke(track, null);
        return ((IEnumerable)found!).OfType<Component>();
    }
}
