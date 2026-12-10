using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using MemberService.Api.Controllers;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using MemberService.Api.Legacy;
using MemberService.Api.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace MemberService.Tests;

[TestClass]
public class ResilienceAndObservabilityTests
{
    private const string TestKey = "FitlifeDigital-Dev-Secret-Key-2026-Min32Chars!";
    private static readonly Guid TrainerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TheisId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static WebApplicationFactory<Program> CreateFactory(ILegacyMemberSystem? customLegacy = null)
    {
        var repo = new InMemoryMemberRepository();
        repo.AddAsync(new Member(TheisId, "Theis", TrainerId)).Wait();

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = TestKey,
                    ["Jwt:Issuer"] = "FitlifeIdentity",
                    ["Jwt:Audience"] = "FitlifeDigital"
                });
            });
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IMemberRepository>();
                services.AddSingleton<IMemberRepository>(repo);

                if (customLegacy is not null)
                {
                    services.RemoveAll<ILegacyMemberSystem>();
                    services.AddSingleton(customLegacy);

                    services.RemoveAll<IMembershipStatusAdapter>();
                    var fastPipeline = LegacyMemberAdapter.CreatePipeline(
                        attemptTimeout: TimeSpan.FromMilliseconds(120),
                        baseRetryDelay: TimeSpan.FromMilliseconds(15),
                        maxRetryAttempts: 1);
                    services.AddScoped<IMembershipStatusAdapter>(sp =>
                        new LegacyMemberAdapter(sp.GetRequiredService<ILegacyMemberSystem>(), fastPipeline));
                }
            });
        });
    }

    private static string CreateJwt(Guid userId, string role)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        };
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: "FitlifeIdentity",
            audience: "FitlifeDigital",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [TestMethod]
    public async Task Adapter_retries_transient_failure_from_2012_system_and_succeeds()
    {
        var memberId = Guid.NewGuid();
        var attempts = 0;
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .Returns(() =>
            {
                attempts++;
                if (attempts == 1)
                    throw new HttpRequestException("Midlertidig netværksfejl mod 2012-system");
                return Task.FromResult<LegacyMemberRecord?>(new LegacyMemberRecord(1001, "BETALT", 1));
            });

        var pipeline = LegacyMemberAdapter.CreatePipeline(
            attemptTimeout: TimeSpan.FromMilliseconds(500),
            baseRetryDelay: TimeSpan.FromMilliseconds(10),
            maxRetryAttempts: 2);
        var adapter = new LegacyMemberAdapter(legacy.Object, pipeline);

        var status = await adapter.GetStatusAsync(memberId);

        Assert.AreEqual(2, attempts);
        Assert.IsTrue(status.IsActive);
    }

    [TestMethod]
    public async Task Adapter_times_out_when_2012_system_hangs()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .Returns(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                return new LegacyMemberRecord(1001, "BETALT", 1);
            });

        var pipeline = LegacyMemberAdapter.CreatePipeline(
            attemptTimeout: TimeSpan.FromMilliseconds(60),
            baseRetryDelay: TimeSpan.FromMilliseconds(10),
            maxRetryAttempts: 0);
        var adapter = new LegacyMemberAdapter(legacy.Object, pipeline);

        await Assert.ThrowsExceptionAsync<TimeoutRejectedException>(() => adapter.GetStatusAsync(memberId));
    }

    [TestMethod]
    public async Task Adapter_opens_circuit_breaker_after_repeated_failures()
    {
        var memberId = Guid.NewGuid();
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(memberId))
            .ThrowsAsync(new HttpRequestException("2012-system er nede"));

        var pipeline = LegacyMemberAdapter.CreatePipeline(
            attemptTimeout: TimeSpan.FromMilliseconds(200),
            baseRetryDelay: TimeSpan.FromMilliseconds(5),
            maxRetryAttempts: 0);
        var adapter = new LegacyMemberAdapter(legacy.Object, pipeline);

        // MinimumThroughput er 4 -> 4 fejl i træk åbner circuit breakeren
        for (var i = 0; i < 4; i++)
        {
            await Assert.ThrowsExceptionAsync<HttpRequestException>(() => adapter.GetStatusAsync(memberId));
        }

        await Assert.ThrowsExceptionAsync<BrokenCircuitException>(() => adapter.GetStatusAsync(memberId));
    }

    [TestMethod]
    public async Task MembershipStatus_endpoint_returns_503_ProblemDetails_when_2012_system_fails()
    {
        var legacy = new Mock<ILegacyMemberSystem>();
        legacy.Setup(s => s.GetMemberAsync(It.IsAny<Guid>()))
            .ThrowsAsync(new HttpRequestException("2012 SQL Server nede"));

        using var factory = CreateFactory(legacy.Object);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TrainerId, "trainer"));

        var response = await client.GetAsync($"/api/members/{TheisId}/membership-status");

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.IsNotNull(problem);
        Assert.AreEqual(503, problem.Status);
    }

    [TestMethod]
    public async Task MembershipStatus_endpoint_resolves_default_DI_pipeline_and_returns_200_OK()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TrainerId, "trainer"));

        var response = await client.GetAsync($"/api/members/{TheisId}/membership-status");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<MembershipStatusDto>();
        Assert.IsNotNull(dto);
        Assert.IsTrue(dto.IsActive);
    }

    [TestMethod]
    public async Task CorrelationId_and_ServedBy_headers_are_propagated_on_responses()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TrainerId, "trainer"));
        client.DefaultRequestHeaders.Add(CorrelationIdMiddleware.HeaderName, "corr-fitlife-test-123");

        var response = await client.GetAsync($"/api/members/{TheisId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(
            "corr-fitlife-test-123",
            response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
        Assert.IsTrue(response.Headers.Contains(CorrelationIdMiddleware.ServedByHeaderName));
    }

    [TestMethod]
    public async Task CreateMember_rejects_empty_or_too_long_name_with_400_BadRequest()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TrainerId, "trainer"));

        var emptyResp = await client.PostAsJsonAsync("/api/members", new CreateMemberRequest("", TrainerId));
        var longResp = await client.PostAsJsonAsync("/api/members", new CreateMemberRequest(new string('A', 101), TrainerId));

        Assert.AreEqual(HttpStatusCode.BadRequest, emptyResp.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, longResp.StatusCode);
    }
}
