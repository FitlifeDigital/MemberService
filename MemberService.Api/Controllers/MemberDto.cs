using System.ComponentModel.DataAnnotations;
using MemberService.Api.Domain;

namespace MemberService.Api.Controllers;

public record MemberDto(Guid Id, string Name, Guid TrainerId, bool HasConsent)
{
    public static MemberDto From(Member m) => new(m.Id, m.Name, m.TrainerId, m.CanShareActivityWithTrainer());
}

public record CreateMemberRequest(
    [Required(AllowEmptyStrings = false, ErrorMessage = "Medlemsnavn er påkrævet.")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Medlemsnavn skal være mellem 1 og 100 tegn.")]
    string Name,
    Guid TrainerId);

public record ConsentRequest(bool ShareActivity);

public record MembershipStatusDto(bool HasPaid, bool HasActiveAccess, bool IsActive)
{
    public static MembershipStatusDto From(MembershipStatus s) => new(s.HasPaid, s.HasActiveAccess, s.IsActive);
}
