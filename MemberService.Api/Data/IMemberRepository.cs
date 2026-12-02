// Api/Data/IMemberRepository.cs
using MemberService.Api.Domain;
namespace MemberService.Api.Data;

public interface IMemberRepository
{
    Task<Member?> GetAsync(Guid id);
    Task<IReadOnlyList<Member>> GetByTrainerAsync(Guid trainerId);
    Task AddAsync(Member member);
    Task SaveAsync(Member member);
}