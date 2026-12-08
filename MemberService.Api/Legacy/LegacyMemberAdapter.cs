using MemberService.Api.Domain;

namespace MemberService.Api.Legacy;

public interface IMembershipStatusAdapter
{
    Task<MembershipStatus> GetStatusAsync(Guid memberId);
}

public class LegacyMemberAdapter(ILegacyMemberSystem legacySystem) : IMembershipStatusAdapter
{
    public async Task<MembershipStatus> GetStatusAsync(Guid memberId)
    {
        var record = await legacySystem.GetMemberAsync(memberId);
        if (record is null)
            return MembershipStatus.Inactive;

        var hasPaid = string.Equals(record.BetalingsStatusKode, "BETALT", StringComparison.OrdinalIgnoreCase);
        var hasActiveAccess = record.BrikAktivFlag == 1;

        return new MembershipStatus(hasPaid, hasActiveAccess);
    }
}
