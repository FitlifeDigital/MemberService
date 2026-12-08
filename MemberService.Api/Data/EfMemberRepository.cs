using MemberService.Api.Domain;
using Microsoft.EntityFrameworkCore;
namespace MemberService.Api.Data;

public class EfMemberRepository(MemberDbContext db) : IMemberRepository
{
    public Task<Member?> GetAsync(Guid id) => db.Members.FirstOrDefaultAsync(m => m.Id == id);

    public async Task<IReadOnlyList<Member>> GetByTrainerAsync(Guid trainerId) =>
        await db.Members.Where(m => m.TrainerId == trainerId).ToListAsync();

    public async Task AddAsync(Member member) { db.Members.Add(member); await db.SaveChangesAsync(); }

    public Task SaveAsync(Member member) => db.SaveChangesAsync();
}