using tvardero.JetBrains.Annotations;

namespace tvardero.DVDedicatedServer.Server.Types;

[PublicAPI]
public class Junction : IRailGraphEdge
{
    public JunctionId Id { get; set; } = JunctionId.Empty;

    public IRailGraphEdge? EntryTrack { get; set; }

    public IRailGraphEdge[] BranchTracks { get; set; } = [];

    public sbyte SelectedBranchIndex { get; set; } = -1;

    public IRailGraphEdge? SelectedBranch =>
        SelectedBranchIndex < 0 || SelectedBranchIndex >= BranchTracks.Length ? null : BranchTracks[SelectedBranchIndex];

    /// <inheritdoc />
    public bool IsCurrentlyConnectedTo(IRailGraphEdge? other)
    {
        if (other == null) return false;

        return other == EntryTrack || other == SelectedBranch;
    }

    /// <inheritdoc />
    public IRailGraphEdge? TravelToNext(IRailGraphEdge? travelingFrom)
    {
        return TravelToNext(travelingFrom, true);
    }

    public IRailGraphEdge? TravelToNext(IRailGraphEdge? travelingFrom, bool allowCuttingInto)
    {
        if (travelingFrom == null) return null;

        if (travelingFrom == EntryTrack) return SelectedBranch;

        if (allowCuttingInto)
        {
            if (BranchTracks.Contains(travelingFrom)) return EntryTrack;
        }
        else if (travelingFrom == SelectedBranch) return EntryTrack;

        return null;
    }
}
