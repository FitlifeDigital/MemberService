using MemberService.Api.Data;
using MemberService.Api.Domain;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IMemberRepository, InMemoryMemberRepository>();

var app = builder.Build();

var repo = app.Services.GetRequiredService<IMemberRepository>();
var trainerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
await repo.AddAsync(new Member(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Theis", trainerId));
await repo.AddAsync(new Member(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Mikkel", trainerId));

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();