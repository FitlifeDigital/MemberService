// Api/Domain/Member.cs
namespace MemberService.Api.Domain;

public class Member
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = "";
    public Guid TrainerId { get; private set; }
    public Consent Consent { get; private set; } = Consent.None;

    private Member() { } // til EF Core senere

    public Member(Guid id, string name, Guid trainerId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Et medlem skal have et navn.", nameof(name));
        Id = id;
        Name = name;
        TrainerId = trainerId;
    }

    public void GiveConsent() => Consent = Consent.Given();
    public void WithdrawConsent() => Consent = Consent.None;
    public bool CanShareActivityWithTrainer() => Consent.ShareActivity;
}