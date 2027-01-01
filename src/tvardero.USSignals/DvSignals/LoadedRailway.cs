using tvardero.USSignals.Placement;

namespace tvardero.USSignals.DvSignals;

/// <summary>
/// The railway of the loaded world: the game's objects, the station map of them and the signals placed by it. Whatever needs any
/// of these after placement reads it here.
/// </summary>
internal sealed class LoadedRailway(WorldTracks world, SignalPlan plan, List<object> controllers)
{
    /// <summary>Of the last placement, or null if US signals were not placed.</summary>
    public static LoadedRailway? Current;

    public readonly WorldTracks World = world;

    public readonly SignalPlan Plan = plan;

    /// <summary>DV Signals' controllers, those of the plan's signals in its order.</summary>
    public readonly List<object> Controllers = controllers;

    private readonly HashSet<object> _spurs = [.. world.Tracks.Where((_, i) => plan.Map.IsSpur(i))];

    /// <summary>The blocks of the open line, once the intermediate signals are placed.</summary>
    public AbsBlocks? Blocks;

    public StationMap Map => Plan.Map;

    /// <summary>Whether one of the game's tracks is a spur.</summary>
    public bool IsSpur(object track) => _spurs.Contains(track);
}
