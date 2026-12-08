using System.Text;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using MemberService.Api.Legacy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// --- Services (før builder.Build) ---
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddDbContext<MemberDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("MemberDb")));
builder.Services.AddScoped<IMemberRepository, EfMemberRepository>();
builder.Services.AddSingleton<ILegacyMemberSystem, SimulatedLegacyMemberSystem>();
builder.Services.AddScoped<IMembershipStatusAdapter, LegacyMemberAdapter>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, config) =>
    {
        var jwtSection = config.GetSection("Jwt");
        var jwtKey = jwtSection["Key"]
            ?? throw new InvalidOperationException("Jwt:Key mangler i konfigurationen.");

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"],
            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// --- Database og seed-data (efter builder.Build, før app.Run) ---
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MemberDbContext>();
    db.Database.Migrate();

    if (!db.Members.Any())
    {
        var trainerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        db.Members.Add(new Member(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Theis", trainerId));
        db.Members.Add(new Member(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Mikkel", trainerId));
        db.SaveChanges();
    }
}

// --- Pipeline ---
app.MapOpenApi();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
