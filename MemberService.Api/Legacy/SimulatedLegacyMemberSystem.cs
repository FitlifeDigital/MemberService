namespace MemberService.Api.Legacy;

public class SimulatedLegacyMemberSystem : ILegacyMemberSystem
{
    private static readonly Dictionary<Guid, LegacyMemberRecord> Records = new()
    {
        // Theis og Mikkel fra seed-data
        [Guid.Parse("22222222-2222-2222-2222-222222222222")] = new(1001, "BETALT", 1),
        [Guid.Parse("33333333-3333-3333-3333-333333333333")] = new(1002, "BETALT", 1)
    };

    public Task<LegacyMemberRecord?> GetMemberAsync(Guid memberId) =>
        Task.FromResult(Records.GetValueOrDefault(memberId));
}
