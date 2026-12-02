// Tests/MembersControllerTests.cs
using MemberService.Api.Controllers;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using Moq;

public class MembersControllerTests
{
    [Fact]
    public async Task Get_returns_404_when_member_does_not_exist()
    {
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(It.IsAny<Guid>())).ReturnsAsync((Member?)null);
        var controller = new MembersController(repo.Object);

        var result = await controller.Get(Guid.NewGuid());

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Get_returns_trainer_and_consent()
    {
        var trainerId = Guid.NewGuid();
        var member = new Member(Guid.NewGuid(), "Theis", trainerId);
        member.GiveConsent();
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(member.Id)).ReturnsAsync(member);
        var controller = new MembersController(repo.Object);

        var result = await controller.Get(member.Id);

        var dto = Assert.IsType<MemberDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(trainerId, dto.TrainerId);
        Assert.True(dto.HasConsent);
    }
}