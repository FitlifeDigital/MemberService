using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Testcontainers.PostgreSql;

namespace MemberService.Tests;

[TestClass]
public class EfMemberRepositoryTests
{
    private static readonly PostgreSqlContainer Db = new PostgreSqlBuilder("postgres:17").Build();

    [ClassInitialize]
    public static Task InitializeAsync(TestContext _) => Db.StartAsync();

    [ClassCleanup]
    public static Task DisposeAsync() => Db.DisposeAsync().AsTask();

    private static MemberDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MemberDbContext>()
            .UseNpgsql(Db.GetConnectionString())
            .Options;
        var context = new MemberDbContext(options);
        context.Database.Migrate();
        return context;
    }

    [TestMethod]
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

            Assert.IsNotNull(loaded);
            Assert.AreEqual(trainerId, loaded.TrainerId);
            Assert.IsTrue(loaded.CanShareActivityWithTrainer());
        }
    }

    [TestMethod]
    public async Task GetByTrainer_only_returns_that_trainers_members()
    {
        var trainerA = Guid.NewGuid();
        var trainerB = Guid.NewGuid();

        await using var ctx = CreateContext();
        var repo = new EfMemberRepository(ctx);
        await repo.AddAsync(new Member(Guid.NewGuid(), "Theis", trainerA));
        await repo.AddAsync(new Member(Guid.NewGuid(), "Mikkel", trainerB));

        var result = await repo.GetByTrainerAsync(trainerA);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("Theis", result[0].Name);
    }

    [TestMethod]
    public async Task DatabaseHealthCheck_returns_healthy_when_database_is_running()
    {
        await using var ctx = CreateContext();
        var check = new DatabaseHealthCheck(ctx);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
    }

    [TestMethod]
    public async Task DatabaseHealthCheck_returns_unhealthy_when_database_is_unreachable()
    {
        var options = new DbContextOptionsBuilder<MemberDbContext>()
            .UseNpgsql("Host=localhost;Port=1;Database=members;Username=postgres;Password=dev;Timeout=1")
            .Options;
        await using var ctx = new MemberDbContext(options);
        var check = new DatabaseHealthCheck(ctx);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Unhealthy, result.Status);
    }
}
