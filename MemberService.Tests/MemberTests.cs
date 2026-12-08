using MemberService.Api.Domain;

namespace MemberService.Tests;

[TestClass]
public class MemberTests
{
    [TestMethod]
    public void Trainer_cannot_see_activity_without_consent()
    {
        var member = new Member(Guid.NewGuid(), "Theis", trainerId: Guid.NewGuid());

        Assert.IsFalse(member.CanShareActivityWithTrainer());
    }

    [TestMethod]
    public void Trainer_can_see_activity_after_consent_is_given()
    {
        var member = new Member(Guid.NewGuid(), "Theis", trainerId: Guid.NewGuid());

        member.GiveConsent();

        Assert.IsTrue(member.CanShareActivityWithTrainer());
    }

    [TestMethod]
    public void Member_must_have_a_name()
    {
        Assert.ThrowsException<ArgumentException>(() => new Member(Guid.NewGuid(), "", Guid.NewGuid()));
    }

    [TestMethod]
    public void Consent_can_be_withdrawn()
    {
        var member = new Member(Guid.NewGuid(), "Theis", Guid.NewGuid());
        member.GiveConsent();
        member.WithdrawConsent();

        Assert.IsFalse(member.CanShareActivityWithTrainer());
    }
}
