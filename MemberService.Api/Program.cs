using MemberService.Api.Data;
using MemberService.Api.Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Services (før builder.Build) ---
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddDbContext<MemberDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("MemberDb")));
builder.Services.AddScoped<IMemberRepository, EfMemberRepository>();

var app = builder.Build();

// --- Database og seed-data (efter builder.Build, før app.Run) ---
using (var scope = app.Services.CreateScope())
{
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

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();