// Api/Data/InMemoryMemberRepository.cs
using System.Collections.Concurrent;
using MemberService.Api.Domain;
namespace MemberService.Api.Data;

public class InMemoryMemberRepository : IMemberRepository
{
    private readonly ConcurrentDictionary<Guid, Member> _members = new();

    public Task<Member?> GetAsync(Guid id) =>
        Task.FromResult(_members.TryGetValue(id, out var m) ? m : null);

    public Task<IReadOnlyList<Member>> GetByTrainerAsync(Guid trainerId) =>
        Task.FromResult<IReadOnlyList<Member>>(_members.Values.Where(m => m.TrainerId == trainerId).ToList());

    public Task AddAsync(Member member) { _members[member.Id] = member; return Task.CompletedTask; }
    public Task SaveAsync(Member member) { _members[member.Id] = member; return Task.CompletedTask; }
}