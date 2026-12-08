using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using MemberService.Api.Controllers;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace MemberService.Tests;

[TestClass]
public class JwtAuthTests
{
    private const string TestKey = "FitlifeDigital-Dev-Secret-Key-2026-Min32Chars!";
    private static readonly Guid TrainerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TheisId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid MikkelId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static HttpClient CreateTestClient()
    {
        var repo = new InMemoryMemberRepository();
        repo.AddAsync(new Member(TheisId, "Theis", TrainerId)).Wait();
        repo.AddAsync(new Member(MikkelId, "Mikkel", TrainerId)).Wait();

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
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
            });
        });

        return factory.CreateClient();
    }

    private static string CreateJwt(Guid userId, string role, string key = TestKey)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        };
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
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
    public async Task Endpoints_require_valid_jwt_and_return_401_without_token()
    {
        using var client = CreateTestClient();

        var response = await client.GetAsync($"/api/members/{TheisId}");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task Endpoints_return_401_when_jwt_is_signed_with_wrong_key()
    {
        using var client = CreateTestClient();
        var forgedToken = CreateJwt(TrainerId, "trainer", "Wrong-Secret-Key-That-Does-Not-Match-Identity!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forgedToken);

        var response = await client.GetAsync($"/api/members/{TheisId}");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task Trainer_can_only_fetch_own_members_via_jwt()
    {
        using var client = CreateTestClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TrainerId, "trainer"));

        var ownResponse = await client.GetAsync($"/api/trainers/{TrainerId}/members");
        var otherTrainerResponse = await client.GetAsync($"/api/trainers/{Guid.NewGuid()}/members");

        Assert.AreEqual(HttpStatusCode.OK, ownResponse.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, otherTrainerResponse.StatusCode);
    }

    [TestMethod]
    public async Task Member_can_only_update_own_consent_via_jwt()
    {
        using var client = CreateTestClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateJwt(TheisId, "member"));

        var ownConsent = await client.PutAsJsonAsync($"/api/members/{TheisId}/consent", new ConsentRequest(true));
        var mikkelsConsent = await client.PutAsJsonAsync($"/api/members/{MikkelId}/consent", new ConsentRequest(true));

        Assert.AreEqual(HttpStatusCode.NoContent, ownConsent.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, mikkelsConsent.StatusCode);
    }
}
