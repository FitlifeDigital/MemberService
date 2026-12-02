using MemberService.Api.Domain;

namespace MemberService.Tests;

public class MemberTests
{
    [Fact]
    public void Trainer_cannot_see_activity_without_consent()
    {
        var member = new Member(Guid.NewGuid(), "Theis", trainerId: Guid.NewGuid());

        Assert.False(member.CanShareActivityWithTrainer());
    }

    [Fact]
    public void Trainer_can_see_activity_after_consent_is_given()
    {
        var member = new Member(Guid.NewGuid(), "Theis", trainerId: Guid.NewGuid());

        member.GiveConsent();

        Assert.True(member.CanShareActivityWithTrainer());
    }

    [Fact]
    public void Member_must_have_a_name()
    {
        Assert.Throws<ArgumentException>(() => new Member(Guid.NewGuid(), "", Guid.NewGuid()));
    }

    [Fact]
    public void Consent_can_be_withdrawn()
    {
        var member = new Member(Guid.NewGuid(), "Theis", Guid.NewGuid());
        member.GiveConsent();
        member.WithdrawConsent();

        Assert.False(member.CanShareActivityWithTrainer());
    }
}