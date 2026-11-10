using Lantern.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Data;

public class LanternDbContext(DbContextOptions<LanternDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<PlayerProfile> Profiles => Set<PlayerProfile>();
    public DbSet<Completion> Completions => Set<Completion>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<PlayerProfile>(e =>
        {
            e.ToTable("PlayerProfiles", t => t.HasCheckConstraint("CK_PlayerProfiles_Nickname_Length", "[Nickname] IS NULL OR LEN([Nickname]) >= 3"));
            e.HasKey(p => p.UserId);
            e.HasOne(p => p.User)
                .WithOne(u => u.Profile)
                .HasForeignKey<PlayerProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.Property(p => p.Nickname).HasMaxLength(20);
            e.Property(p => p.CityId).HasMaxLength(32).IsRequired();
            e.Property(p => p.Km).HasPrecision(8, 1);

            // Unique ignoring case (SQL Server's default collation is case-insensitive), but only when set.
            e.HasIndex(p => p.Nickname).IsUnique().HasFilter("[Nickname] IS NOT NULL");
            e.HasIndex(p => new { p.CityId, p.Points });
        });

        builder.Entity<Completion>(e =>
        {
            e.ToTable("Completions");
            e.HasKey(c => c.Id);
            e.Property(c => c.QuestId).HasMaxLength(64).IsRequired();
            e.HasIndex(c => new { c.UserId, c.QuestId }).IsUnique();
            e.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
