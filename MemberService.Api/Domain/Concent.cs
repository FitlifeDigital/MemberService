// Api/Domain/Consent.cs
namespace MemberService.Api.Domain;

public record Consent(bool ShareActivity, DateTime? GivenAt)
{
    public static Consent None => new(false, null);
    public static Consent Given() => new(true, DateTime.UtcNow);
}