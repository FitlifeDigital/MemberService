using System.Security.Claims;
using MemberService.Api.Domain;

namespace MemberService.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : null;
    }

    public static bool HasRole(this ClaimsPrincipal user, string role) =>
        user.Claims.Any(c =>
            (c.Type == ClaimTypes.Role || c.Type == "role") &&
            c.Value.Equals(role, StringComparison.OrdinalIgnoreCase));

    public static bool IsTrainer(this ClaimsPrincipal user, Guid trainerId) =>
        user.HasRole("trainer") && user.GetUserId() == trainerId;

    public static bool IsMember(this ClaimsPrincipal user, Guid memberId) =>
        user.HasRole("member") && user.GetUserId() == memberId;

    public static bool CanView(this ClaimsPrincipal user, Member member) =>
        user.IsTrainer(member.TrainerId) ||
        user.IsMember(member.Id) ||
        user.HasRole("service");
}
