using System.Text;
using MemberService.Api.Data;
using MemberService.Api.Domain;
using MemberService.Api.Legacy;
using MemberService.Api.Observability;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Polly;
using Polly.Registry;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// --- Observability: Struktureret JSON-logging med scopes (CorrelationId, Service, Instance) i container/prod ---
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
{
    builder.Logging.ClearProviders();
    builder.Logging.AddJsonConsole(options =>
    {
        options.IncludeScopes = true;
        options.UseUtcTimestamp = true;
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    });
}

// --- Services (før builder.Build) ---
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.TraceIdentifier;
        ctx.ProblemDetails.Extensions["servedBy"] = Environment.MachineName;
    };
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

// Resiliens mod PostgreSQL i skyen (automatisk retry ved transiente netværksfejl)
builder.Services.AddDbContext<MemberDbContext>(o =>
    o.UseNpgsql(
        builder.Configuration.GetConnectionString("MemberDb"),
        npgsql => npgsql.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null)));

// Resiliens mod 2012-medlemssystemet: Timeout + Exponential Retry + Circuit Breaker (Polly)
builder.Services.AddResiliencePipeline(
    LegacyMemberAdapter.PipelineKey,
    pipelineBuilder => LegacyMemberAdapter.ConfigurePipeline(pipelineBuilder));

builder.Services.AddScoped<IMemberRepository, EfMemberRepository>();
builder.Services.AddSingleton<ILegacyMemberSystem, SimulatedLegacyMemberSystem>();
builder.Services.AddScoped<IMembershipStatusAdapter>(sp =>
    new LegacyMemberAdapter(
        sp.GetRequiredService<ILegacyMemberSystem>(),
        sp.GetRequiredService<ResiliencePipelineProvider<string>>().GetPipeline(LegacyMemberAdapter.PipelineKey),
        sp.GetRequiredService<ILogger<LegacyMemberAdapter>>()));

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

// --- Database og idempotent seed-data med PostgreSQL advisory lock (sikkert ved 2+ skalerede replikaer) ---
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<MemberDbContext>();
    var conn = db.Database.GetDbConnection();
    await conn.OpenAsync();
    try
    {
        await using (var lockCmd = conn.CreateCommand())
        {
            lockCmd.CommandText = "SELECT pg_advisory_lock(424242);";
            await lockCmd.ExecuteNonQueryAsync();
        }

        await db.Database.MigrateAsync();

        var trainerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var theisId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var mikkelId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        if (!await db.Members.AnyAsync(m => m.Id == theisId))
        {
            db.Members.Add(new Member(theisId, "Theis", trainerId));
        }

        if (!await db.Members.AnyAsync(m => m.Id == mikkelId))
        {
            db.Members.Add(new Member(mikkelId, "Mikkel", trainerId));
        }

        await db.SaveChangesAsync();
    }
    finally
    {
        if (conn.State == System.Data.ConnectionState.Open)
        {
            await using var unlockCmd = conn.CreateCommand();
            unlockCmd.CommandText = "SELECT pg_advisory_unlock(424242);";
            await unlockCmd.ExecuteNonQueryAsync();
            await conn.CloseAsync();
        }
    }
}

// --- Pipeline: Sikkerhed, Fejlhåndtering & Observability ---
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<CorrelationIdMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
