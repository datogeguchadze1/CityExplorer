using Lantern.Api.Data.Entities;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Data;

public class LanternDbContext(DbContextOptions<LanternDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    /// <summary>The keys that sign the email confirmation and password reset links. Kept in the database so links survive a restart or a second server.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    public DbSet<PlayerProfile> Profiles => Set<PlayerProfile>();
    public DbSet<Completion> Completions => Set<Completion>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<DailyQuest> DailyQuests => Set<DailyQuest>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<InviteCode> InviteCodes => Set<InviteCode>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<Tour> Tours => Set<Tour>();
    public DbSet<TourStop> TourStops => Set<TourStop>();

    /// <summary>The PostgreSQL schema that holds every table (not "public", which Supabase exposes through its Data API).</summary>
    public const string Schema = "lantern";

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Every stored time is UTC (the columns are "timestamp with time zone"). PostgreSQL refuses a DateTime whose Kind is
        // not Utc, but date maths such as "midnight in Georgia minus 4 hours" produces Unspecified ones: treat those as UTC,
        // as SQL Server did, and give times read back Kind=Utc.
        configuration.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configuration.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        // Case-insensitive text, so "Dato" and "dato" count as the same nickname.
        builder.HasPostgresExtension("citext");

        builder.Entity<Place>(e =>
        {
            e.ToTable("Places");
            e.HasKey(p => p.Id);
            e.Property(p => p.CityId).HasMaxLength(32).IsRequired();
            e.Property(p => p.Source).HasConversion<string>().HasMaxLength(16);
            e.Property(p => p.OsmId).HasMaxLength(32);
            e.Property(p => p.TitleKa).HasMaxLength(200);
            e.Property(p => p.TitleEn).HasMaxLength(200);
            e.Property(p => p.DescriptionKa).HasMaxLength(1000);
            e.Property(p => p.DescriptionEn).HasMaxLength(1000);
            e.Property(p => p.HintKa).HasMaxLength(400);
            e.Property(p => p.HintEn).HasMaxLength(400);
            e.Property(p => p.Category).HasMaxLength(32).IsRequired();
            // An OpenStreetMap element is imported once; curated places have no OsmId.
            e.HasIndex(p => new { p.Source, p.OsmId }).IsUnique().HasFilter("\"OsmId\" IS NOT NULL");
            e.Property(p => p.SeedKey).HasMaxLength(64);
            e.HasIndex(p => p.SeedKey).IsUnique().HasFilter("\"SeedKey\" IS NOT NULL");
            e.HasIndex(p => new { p.IsActive, p.Lat, p.Lng });
            e.HasIndex(p => new { p.CityId, p.IsActive });
        });

        builder.Entity<Tour>(e =>
        {
            e.ToTable("Tours");
            e.HasKey(t => t.Id);
            e.Property(t => t.Slug).HasMaxLength(64).IsRequired();
            e.Property(t => t.TitleKa).HasMaxLength(200);
            e.Property(t => t.TitleEn).HasMaxLength(200);
            e.Property(t => t.DescriptionKa).HasMaxLength(1000);
            e.Property(t => t.DescriptionEn).HasMaxLength(1000);
            e.HasIndex(t => t.Slug).IsUnique();
            e.HasMany(t => t.Stops).WithOne(s => s.Tour).HasForeignKey(s => s.TourId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TourStop>(e =>
        {
            e.ToTable("TourStops");
            e.HasKey(s => new { s.TourId, s.Position });
            e.HasOne(s => s.Place).WithMany().HasForeignKey(s => s.PlaceId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Season>(e =>
        {
            e.ToTable("Seasons");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(60).IsRequired();
            e.Property(x => x.Prize).HasMaxLength(200);
            e.HasIndex(x => new { x.StartsOn, x.EndsOn });
        });

        builder.Entity<Completion>().HasIndex(c => c.CompletedAt); // week and season boards sum by date

        builder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.UserAgent).HasMaxLength(200);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<InviteCode>(e =>
        {
            e.ToTable("InviteCodes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(16).IsRequired();
            e.Property(x => x.Note).HasMaxLength(200);
            e.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<Submission>(e =>
        {
            e.ToTable("Submissions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.RejectReason).HasMaxLength(32);
            e.Property(x => x.PhotoPath).HasMaxLength(200);
            e.Property(x => x.SelfiePath).HasMaxLength(200);
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.Property(x => x.VerifiedBy).HasMaxLength(32);
            e.Property(x => x.Summary).HasMaxLength(500);
            e.HasIndex(x => new { x.UserId, x.DailyQuestId });
            e.HasIndex(x => x.Sha256);
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.DailyQuest).WithMany().HasForeignKey(x => x.DailyQuestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DailyQuest>(e =>
        {
            e.ToTable("DailyQuests");
            e.HasKey(q => q.Id);
            e.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(16);
            e.Property(q => q.Status).HasConversion<string>().HasMaxLength(16);
            // One quest per difficulty per player per day: this is what freezes the day's quests.
            e.HasIndex(q => new { q.UserId, q.LocalDate, q.Difficulty }).IsUnique();
            e.HasOne(q => q.Place).WithMany().HasForeignKey(q => q.PlaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(q => q.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PlayerProfile>(e =>
        {
            e.ToTable("PlayerProfiles", t => t.HasCheckConstraint("CK_PlayerProfiles_Nickname_Length", "\"Nickname\" IS NULL OR char_length(\"Nickname\") BETWEEN 3 AND 20"));
            e.HasKey(p => p.UserId);
            e.HasOne(p => p.User)
                .WithOne(u => u.Profile)
                .HasForeignKey<PlayerProfile>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.Property(p => p.Nickname).HasColumnType("citext"); // citext has no length; the check constraint keeps it to 3-20
            e.Property(p => p.CityId).HasMaxLength(32).IsRequired();
            e.Property(p => p.Km).HasPrecision(8, 1);

            // Unique ignoring case (the column is citext), but only when set.
            e.HasIndex(p => p.Nickname).IsUnique().HasFilter("\"Nickname\" IS NOT NULL");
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
