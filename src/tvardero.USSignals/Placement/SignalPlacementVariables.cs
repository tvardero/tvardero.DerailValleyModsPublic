namespace tvardero.USSignals.Placement;

/// <summary>
/// The numbers that decide where signals stand. A rulebook may set them in its "signalPlacementVariables" object, each under
/// the name of the property in camel case. Lengths and distances are in metres. A change takes a save reload.
/// </summary>
internal sealed record SignalPlacementVariables
{
    /// <summary>Track between two switches shorter than this cannot hold a train, so it gets no signals.</summary>
    public float TrainLength { get; init; } = 200f;

    /// <summary>How far before its signal a distant stands, if there is room.</summary>
    public float MaxDistantDistance { get; init; } = 800f;

    /// <summary>The closest a distant may move to its signal where there is less room.</summary>
    public float MinDistantDistance { get; init; } = 400f;

    /// <summary>Track kept between a distant and the switch behind which the signal before it stands.</summary>
    public float DistantSwitchGap { get; init; } = 100f;

    /// <summary>How far to the side of its track a signal stands.</summary>
    public float SignalOffset { get; init; } = 2f;

    /// <summary>How near the signal may stand to a switch it guards on the single track side.</summary>
    public float FacingSwitchGap { get; init; } = 12f;

    /// <summary>The same on the side of a leg.</summary>
    public float TrailingSwitchGap { get; init; } = 8f;

    /// <summary>How much farther than that a clear place for a signal is looked for.</summary>
    public float SignalSearchLength { get; init; } = 250f;

    /// <summary>
    /// A signal stands behind every rail crossing within this of where it would be, seen from the trains it holds, and behind
    /// the next one within this of that, so that no train waits on a crossing or between two.
    /// </summary>
    public float CrossingReach { get; init; } = 200f;

    /// <summary>A lead shorter than this cannot serve all the tracks behind it with one signal.</summary>
    public float SharedLeadLength { get; init; } = 40f;

    /// <summary>The same for the lead out of a yard, which can be shorter.</summary>
    public float YardLeadLength { get; init; } = 34f;

    /// <summary>
    /// The same for yards with passenger platforms, and yards with outbound tracks that run through to the mainline. Trains
    /// depart from those, so only a long lead takes the signals off the tracks.
    /// </summary>
    public float DepartureLeadLength { get; init; } = 250f;

    /// <summary>A road through a station at least this long between two switches is a run track, signalled at both ends.</summary>
    public float RunTrackLength { get; init; } = 300f;

    /// <summary>Where this many numbered tracks join, their lead takes the signal even if it is a mainline through the station.</summary>
    public int SharedLeadTracks { get; init; } = 4;

    /// <summary>A part of the railway behind a single lead with at most this many switches is hand-thrown.</summary>
    public int HandThrownSwitches { get; init; } = 8;

    /// <summary>A "--" track shorter than this is a piece of a ladder, not a passthrough track.</summary>
    public float PassthroughLength { get; init; } = 100f;

    /// <summary>A yard's ladder is no farther than this from the end of its passthrough track.</summary>
    public float LadderReach { get; init; } = 600f;

    /// <summary>How far the track beside a signal's own must be from the place where the signal stands.</summary>
    public float TrackClearance { get; init; } = 3.8f;

    /// <summary>Some yard tracks are closer together than the usual clearance.</summary>
    public float TightTrackClearance { get; init; } = 3.2f;

    /// <summary>The last resort for a dwarf between the closest yard tracks.</summary>
    public float SqueezedTrackClearance { get; init; } = 2.9f;

    /// <summary>
    /// How far to the side of its track a dwarf stands where there is no room at the usual offset, and how far it then keeps
    /// from the other tracks.
    /// </summary>
    public float SqueezedSignalOffset { get; init; } = 1.75f;

    /// <summary>How far a mast must stand from the other tracks.</summary>
    public float MastClearance { get; init; } = 2.3f;

    /// <summary>The same for a dwarf.</summary>
    public float DwarfClearance { get; init; } = 1.8f;

    /// <summary>In a yard, a mast that would have to stand this much farther back than a dwarf gives way to the dwarf.</summary>
    public float MastExtraDistance { get; init; } = 30f;
}
