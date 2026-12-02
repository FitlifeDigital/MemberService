// Api/Controllers/MembersController.cs
using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.AspNetCore.Mvc;
namespace MemberService.Api.Controllers;

[ApiController]
[Route("api/members")]
public class MembersController(IMemberRepository repo) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemberDto>> Get(Guid id)
    {
        var member = await repo.GetAsync(id);
        return member is null ? NotFound() : Ok(MemberDto.From(member));
    }

    [HttpGet("/api/trainers/{trainerId:guid}/members")]
    public async Task<ActionResult<IEnumerable<MemberDto>>> GetByTrainer(Guid trainerId)
    {
        var members = await repo.GetByTrainerAsync(trainerId);
        return Ok(members.Select(MemberDto.From));
    }

    [HttpPost]
    public async Task<ActionResult<MemberDto>> Create(CreateMemberRequest request)
    {
        var member = new Member(Guid.NewGuid(), request.Name, request.TrainerId);
        await repo.AddAsync(member);
        return CreatedAtAction(nameof(Get), new { id = member.Id }, MemberDto.From(member));
    }

    [HttpPut("{id:guid}/consent")]
    public async Task<IActionResult> SetConsent(Guid id, ConsentRequest request)
    {
        var member = await repo.GetAsync(id);
        if (member is null) return NotFound();
        if (request.ShareActivity) member.GiveConsent(); else member.WithdrawConsent();
        await repo.SaveAsync(member);
        return NoContent();
    }
}