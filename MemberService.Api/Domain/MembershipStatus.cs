namespace MemberService.Api.Domain;

public record MembershipStatus(bool HasPaid, bool HasActiveAccess)
{
    public bool IsActive => HasPaid && HasActiveAccess;
    public static MembershipStatus Inactive => new(false, false);
}
