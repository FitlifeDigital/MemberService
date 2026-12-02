using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace MemberService.Tests;

public class EfMemberRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();
    
    public Task InitializeAsync() => _db.StartAsync();
    public Task DisposeAsync() => _db.DisposeAsync().AsTask();

    private MemberDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MemberDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .Options;
        var context = new MemberDbContext(options);
        context.Database.Migrate();
        return context;
    }

    [Fact]
    public async Task Consent_is_saved_and_read_back_from_database()
    {
        var id = Guid.NewGuid();
        var trainerId = Guid.NewGuid();

        await using (var ctx = CreateContext())
        {
            var repo = new EfMemberRepository(ctx);
            var member = new Member(id, "Theis", trainerId);
            member.GiveConsent();
            await repo.AddAsync(member);
        }

        await using (var ctx = CreateContext())
        {
            var repo = new EfMemberRepository(ctx);
            var loaded = await repo.GetAsync(id);

            Assert.NotNull(loaded);
            Assert.Equal(trainerId, loaded!.TrainerId);
            Assert.True(loaded.CanShareActivityWithTrainer());
        }
    }

    [Fact]
    public async Task GetByTrainer_only_returns_that_trainers_members()
    {
        var trainerA = Guid.NewGuid();
        var trainerB = Guid.NewGuid();

        await using var ctx = CreateContext();
        var repo = new EfMemberRepository(ctx);
        await repo.AddAsync(new Member(Guid.NewGuid(), "Theis", trainerA));
        await repo.AddAsync(new Member(Guid.NewGuid(), "Mikkel", trainerB));

        var result = await repo.GetByTrainerAsync(trainerA);

        Assert.Single(result);
        Assert.Equal("Theis", result[0].Name);
    }
}