namespace tvardero.USSignals.Placement;

/// <summary>
/// The numbers that decide where signals stand, set in SignalPlacement.json in the mod's folder, each under the name of the
/// property in camel case. Lengths and distances are in metres. A change takes a save reload.
/// </summary>
internal sealed record SignalPlacementVariables
{
    /// <summary>A block at least this long fits a train, which can stop before the next signal.</summary>
    public double TrainLength { get; init; } = 300;

    /// <summary>A yard block at least this long fits a locomotive.</summary>
    public double LocoLength { get; init; } = 25;

    /// <summary>The braking distance of a train.</summary>
    public double MinBlockLength { get; init; } = 600;

    /// <summary>The least distance along the track between a signal and the switch ahead of it.</summary>
    public double MinJunctionClearance { get; init; } = 1.5;

    /// <summary>The width of the room a train takes, loads included.</summary>
    public double TrainWidth { get; init; } = 3.4;

    /// <summary>A "--" track at least this long is a passthrough track, a shorter one is a piece of a ladder.</summary>
    public double PassthroughLength { get; init; } = 130;

    /// <summary>From the side of a train to the near edge of a mast.</summary>
    public double MastOffset { get; init; } = 0.2;

    /// <summary>The same for a dwarf.</summary>
    public double DwarfOffset { get; init; } = 0.05;

    /// <summary>The width of a mast with its head.</summary>
    public double MastWidth { get; init; } = 0.61;

    /// <summary>The width of a dwarf.</summary>
    public double DwarfWidth { get; init; } = 0.23;

    /// <summary>How far before its signal a distant stands, if there is room.</summary>
    public double MaxDistantDistance { get; init; } = 600;

    /// <summary>The closest a distant may move to its signal where there is less room.</summary>
    public double MinDistantDistance { get; init; } = 200;

    /// <summary>
    /// 3 or 4: how many states block signalling has. With 4, blocks between intermediate signals may be half a minimal block
    /// long, and AdvanceApproach warns one block earlier. Set from the rulebook's "absStates".
    /// </summary>
    public int AbsStates { get; init; } = 3;

    /// <summary>Whether the rulebook has intermediate signals. Set from its "abs" group, not by name.</summary>
    public bool Intermediates { get; init; }

    /// <summary>How far from the middle of its track a mast stands.</summary>
    public double MastSide => TrainWidth / 2 + MastOffset + MastWidth / 2;

    /// <summary>The same for a dwarf.</summary>
    public double DwarfSide => TrainWidth / 2 + DwarfOffset + DwarfWidth / 2;

    /// <summary>Names that could be set for the placement before this one. They are accepted and do nothing.</summary>
    public static readonly string[] Retired =
    [
        "signalOffset", "facingSwitchGap", "trailingSwitchGap", "signalSearchLength", "crossingReach", "sharedLeadLength",
        "yardLeadLength", "departureLeadLength", "runTrackLength", "sharedLeadTracks", "handThrownSwitches", "ladderReach",
        "trackClearance", "tightTrackClearance", "squeezedTrackClearance", "squeezedSignalOffset", "mastClearance",
        "dwarfClearance", "mastExtraDistance", "distantSwitchGap", "absStates",
    ];
}
