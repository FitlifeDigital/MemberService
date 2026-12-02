// Api/Controllers/MemberDto.cs
using MemberService.Api.Domain;
namespace MemberService.Api.Controllers;

public record MemberDto(Guid Id, string Name, Guid TrainerId, bool HasConsent)
{
    public static MemberDto From(Member m) => new(m.Id, m.Name, m.TrainerId, m.CanShareActivityWithTrainer());
}

public record CreateMemberRequest(string Name, Guid TrainerId);
public record ConsentRequest(bool ShareActivity);
public record MembershipStatusDto(bool HasPaid, bool HasActiveAccess, bool IsActive)
{
    public static MembershipStatusDto From(MembershipStatus s) => new(s.HasPaid, s.HasActiveAccess, s.IsActive);
}