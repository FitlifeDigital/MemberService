using System.Security.Claims;
using MemberService.Api.Controllers;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace MemberService.Tests;

public class MembersControllerTests
{
    private static MembersController CreateControllerWithUser(IMemberRepository repo, Guid userId, string role)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        };
        var identity = new ClaimsIdentity(claims, "TestJwt");
        return new MembersController(repo)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    [Fact]
    public async Task Get_returns_404_when_member_does_not_exist()
    {
        var trainerId = Guid.NewGuid();
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(It.IsAny<Guid>())).ReturnsAsync((Member?)null);
        var controller = CreateControllerWithUser(repo.Object, trainerId, "trainer");

        var result = await controller.Get(Guid.NewGuid());

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Get_returns_trainer_and_consent_for_own_trainer()
    {
        var trainerId = Guid.NewGuid();
        var member = new Member(Guid.NewGuid(), "Theis", trainerId);
        member.GiveConsent();
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(member.Id)).ReturnsAsync(member);
        var controller = CreateControllerWithUser(repo.Object, trainerId, "trainer");

        var result = await controller.Get(member.Id);

        var dto = Assert.IsType<MemberDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(trainerId, dto.TrainerId);
        Assert.True(dto.HasConsent);
    }

    [Fact]
    public async Task Get_returns_403_when_trainer_requests_another_trainers_member()
    {
        var trainerA = Guid.NewGuid();
        var trainerB = Guid.NewGuid();
        var member = new Member(Guid.NewGuid(), "Theis", trainerB);
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(member.Id)).ReturnsAsync(member);
        var controller = CreateControllerWithUser(repo.Object, trainerA, "trainer");

        var result = await controller.Get(member.Id);

        Assert.IsType<ForbidResult>(result.Result);
    }

    [Fact]
    public async Task GetByTrainer_returns_403_when_trainer_requests_another_trainers_members()
    {
        var trainerA = Guid.NewGuid();
        var trainerB = Guid.NewGuid();
        var repo = new Mock<IMemberRepository>();
        var controller = CreateControllerWithUser(repo.Object, trainerA, "trainer");

        var result = await controller.GetByTrainer(trainerB);

        Assert.IsType<ForbidResult>(result.Result);
        repo.Verify(r => r.GetByTrainerAsync(It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task GetByTrainer_returns_members_when_trainer_requests_own_members()
    {
        var trainerId = Guid.NewGuid();
        var members = new List<Member> { new(Guid.NewGuid(), "Theis", trainerId) };
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetByTrainerAsync(trainerId)).ReturnsAsync(members);
        var controller = CreateControllerWithUser(repo.Object, trainerId, "Trainer");

        var result = await controller.GetByTrainer(trainerId);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dtos = Assert.IsAssignableFrom<IEnumerable<MemberDto>>(ok.Value);
        Assert.Single(dtos);
    }

    [Fact]
    public async Task SetConsent_returns_403_when_trainer_tries_to_change_consent()
    {
        var trainerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var repo = new Mock<IMemberRepository>();
        var controller = CreateControllerWithUser(repo.Object, trainerId, "trainer");

        var result = await controller.SetConsent(memberId, new ConsentRequest(true));

        Assert.IsType<ForbidResult>(result);
        repo.Verify(r => r.SaveAsync(It.IsAny<Member>()), Times.Never);
    }

    [Fact]
    public async Task SetConsent_returns_403_when_member_tries_to_change_another_members_consent()
    {
        var theisId = Guid.NewGuid();
        var mikkelId = Guid.NewGuid();
        var repo = new Mock<IMemberRepository>();
        var controller = CreateControllerWithUser(repo.Object, theisId, "member");

        var result = await controller.SetConsent(mikkelId, new ConsentRequest(true));

        Assert.IsType<ForbidResult>(result);
        repo.Verify(r => r.SaveAsync(It.IsAny<Member>()), Times.Never);
    }

    [Fact]
    public async Task SetConsent_updates_consent_when_member_updates_own_consent()
    {
        var theisId = Guid.NewGuid();
        var theis = new Member(theisId, "Theis", Guid.NewGuid());
        var repo = new Mock<IMemberRepository>();
        repo.Setup(r => r.GetAsync(theisId)).ReturnsAsync(theis);
        var controller = CreateControllerWithUser(repo.Object, theisId, "member");

        var result = await controller.SetConsent(theisId, new ConsentRequest(true));

        Assert.IsType<NoContentResult>(result);
        Assert.True(theis.CanShareActivityWithTrainer());
        repo.Verify(r => r.SaveAsync(theis), Times.Once);
    }
}
