using MemberService.Api.Domain;
using Microsoft.EntityFrameworkCore;
namespace MemberService.Api.Data;

public class MemberDbContext(DbContextOptions<MemberDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Member>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Name).IsRequired().HasMaxLength(100);
            e.OwnsOne(m => m.Consent, c =>
            {
                c.Property(x => x.ShareActivity).HasColumnName("ConsentShareActivity");
                c.Property(x => x.GivenAt).HasColumnName("ConsentGivenAt");
            });
        });
    }
}