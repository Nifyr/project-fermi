namespace Fe3hRandomizer.Models;
public sealed record ClassCertification(int ClassIndex, byte ExamItemId, byte GenderAvailability, IReadOnlyList<byte> RequiredRanks)
{
    public byte MatchingEligibility { get; init; }
}
