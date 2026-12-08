using MemberService.Api.Legacy;
using Moq;

namespace MemberService.Tests;

[TestClass]
public class LegacyMemberAdapterTests
{
    [TestMethod]
    public async Task Active_paid_legacy_record_is_mapped_to_active_membership()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .ReturnsAsync(new LegacyMemberRecord(KundeNr: 1001, BetalingsStatusKode: "BETALT", BrikAktivFlag: 1));
        var adapter = new LegacyMemberAdapter(legacy.Object);

        var status = await adapter.GetStatusAsync(memberId);

        Assert.IsTrue(status.HasPaid);
        Assert.IsTrue(status.HasActiveAccess);
        Assert.IsTrue(status.IsActive);
    }

    [TestMethod]
    public async Task Unpaid_legacy_record_is_mapped_to_inactive_membership()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .ReturnsAsync(new LegacyMemberRecord(KundeNr: 1002, BetalingsStatusKode: "RESTANCE", BrikAktivFlag: 1));
        var adapter = new LegacyMemberAdapter(legacy.Object);

        var status = await adapter.GetStatusAsync(memberId);

        Assert.IsFalse(status.HasPaid);
        Assert.IsTrue(status.HasActiveAccess);
        Assert.IsFalse(status.IsActive);
    }

    [TestMethod]
    public async Task Blocked_keyfob_in_legacy_system_is_mapped_to_inactive_membership()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .ReturnsAsync(new LegacyMemberRecord(KundeNr: 1003, BetalingsStatusKode: "BETALT", BrikAktivFlag: 0));
        var adapter = new LegacyMemberAdapter(legacy.Object);

        var status = await adapter.GetStatusAsync(memberId);

        Assert.IsTrue(status.HasPaid);
        Assert.IsFalse(status.HasActiveAccess);
        Assert.IsFalse(status.IsActive);
    }

    [TestMethod]
    public async Task Unknown_member_in_legacy_system_returns_inactive_status()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId)).ReturnsAsync((LegacyMemberRecord?)null);
        var adapter = new LegacyMemberAdapter(legacy.Object);

        var status = await adapter.GetStatusAsync(memberId);

        Assert.IsFalse(status.HasPaid);
        Assert.IsFalse(status.HasActiveAccess);
        Assert.IsFalse(status.IsActive);
    }

    [TestMethod]
    public async Task SimulatedLegacyMemberSystem_has_active_testdata_for_seeded_members()
    {
        var theisId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var adapter = new LegacyMemberAdapter(new SimulatedLegacyMemberSystem());

        var status = await adapter.GetStatusAsync(theisId);

        Assert.IsTrue(status.IsActive);
    }
}
