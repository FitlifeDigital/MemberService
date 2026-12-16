using MemberService.Api.Auth;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using MemberService.Api.Legacy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace MemberService.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/members")]
public class MembersController(IMemberRepository repo, ILogger<MembersController>? logger = null) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemberDto>> Get(Guid id)
    {
        var member = await repo.GetAsync(id);
        if (member is null) return NotFound();
        if (!User.CanView(member)) return Forbid();
        return Ok(MemberDto.From(member));
    }

    [HttpGet("/api/trainers/{trainerId:guid}/members")]
    public async Task<ActionResult<IEnumerable<MemberDto>>> GetByTrainer(Guid trainerId)
    {
        if (!User.IsTrainer(trainerId)) return Forbid();
        var members = await repo.GetByTrainerAsync(trainerId);
        return Ok(members.Select(MemberDto.From));
    }

    [HttpPost]
    public async Task<ActionResult<MemberDto>> Create(CreateMemberRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
        {
            return ValidationProblem(detail: "Medlemsnavn skal være mellem 1 og 100 tegn.");
        }

        if (request.TrainerId == Guid.Empty)
        {
            return ValidationProblem(detail: "TrainerId må ikke være tom.");
        }

        if (!User.IsTrainer(request.TrainerId)) return Forbid();

        var member = new Member(Guid.NewGuid(), request.Name.Trim(), request.TrainerId);
        await repo.AddAsync(member);
        logger?.LogInformation("Oprettede nyt medlem {MemberId} tilknyttet træner {TrainerId}", member.Id, member.TrainerId);
        return CreatedAtAction(nameof(Get), new { id = member.Id }, MemberDto.From(member));
    }

    [HttpPut("{id:guid}/consent")]
    public async Task<IActionResult> SetConsent(Guid id, ConsentRequest request)
    {
        if (!User.IsMember(id)) return Forbid();
        var member = await repo.GetAsync(id);
        if (member is null) return NotFound();
        if (request.ShareActivity) member.GiveConsent(); else member.WithdrawConsent();
        await repo.SaveAsync(member);
        logger?.LogInformation("Opdaterede GDPR-samtykke for medlem {MemberId} til ShareActivity={ShareActivity}", id, request.ShareActivity);
        return NoContent();
    }

    [HttpGet("{id:guid}/membership-status")]
    public async Task<ActionResult<MembershipStatusDto>> GetMembershipStatus(
        Guid id,
        [FromServices] IMembershipStatusAdapter statusAdapter,
        CancellationToken cancellationToken = default)
    {
        var member = await repo.GetAsync(id);
        if (member is null) return NotFound();
        if (!User.CanView(member)) return Forbid();

        try
        {
            var status = await statusAdapter.GetStatusAsync(id, cancellationToken);
            return Ok(MembershipStatusDto.From(status));
        }
        catch (BrokenCircuitException ex)
        {
            logger?.LogWarning(ex, "Circuit breaker er åben mod 2012-medlemssystemet for medlem {MemberId}", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "2012-medlemssystemet er midlertidigt isoleret (Circuit Breaker åben)",
                Detail = "Gentagne fejl mod 2012-systemet åbnede circuit breakeren for at beskytte MemberService."
            });
        }
        catch (TimeoutRejectedException ex)
        {
            logger?.LogWarning(ex, "Timeout mod 2012-medlemssystemet for medlem {MemberId}", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Timeout mod 2012-medlemssystemet",
                Detail = "2012-systemet svarede ikke inden for tidsgrænsen trods automatiske retries."
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogError(ex, "Fejl ved opslag i 2012-medlemssystemet for medlem {MemberId}", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "2012-medlemssystemet er midlertidigt utilgængeligt",
                Detail = "Kunne ikke hente betalings- og adgangsstatus fra 2012-systemet."
            });
        }
    }
}
