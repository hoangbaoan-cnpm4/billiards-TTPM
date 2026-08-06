using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Web.Data
{
    public class AppDbContext : IdentityDbContext<AppUser>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Athlete> Athletes { get; set; }
        public DbSet<AthleteAlias> AthleteAliases { get; set; }
        public DbSet<Tournament> Tournaments { get; set; }
        public DbSet<RegistrationRequest> RegistrationRequests { get; set; }
        public DbSet<TournamentStage> TournamentStages { get; set; }
        public DbSet<TournamentEntrant> TournamentEntrants { get; set; }
        public DbSet<TierThreshold> TierThresholds { get; set; }
        public DbSet<TierHandicapRule> TierHandicapRules { get; set; }
        public DbSet<TournamentGroup> TournamentGroups { get; set; }
        public DbSet<GroupMember> GroupMembers { get; set; }
        public DbSet<Match> Matches { get; set; }
        public DbSet<RatingTransaction> RatingTransactions { get; set; }
        
        public DbSet<TournamentPrize> TournamentPrizes { get; set; }
        public DbSet<TournamentSponsor> TournamentSponsors { get; set; }
        public DbSet<TournamentEntrantMember> TournamentEntrantMembers { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // AuditLog Configuration
            builder.Entity<AuditLog>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => e.CreatedAtUtc);
            });

            // Athlete Configuration
            builder.Entity<Athlete>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => e.NormalizedName);
                b.HasIndex(e => e.SearchName);
                b.HasIndex(e => e.GlobalRating).IsDescending();
                
                b.HasMany(e => e.Aliases)
                 .WithOne(a => a.Athlete)
                 .HasForeignKey(a => a.AthleteId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // Tournament Configuration
            builder.Entity<Tournament>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => e.Slug).IsUnique();
                b.HasIndex(e => e.Status);
            });

            // RegistrationRequest Configuration
            builder.Entity<RegistrationRequest>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TournamentStage Configuration
            builder.Entity<TournamentStage>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TournamentEntrant Configuration
            builder.Entity<TournamentEntrant>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TournamentEntrantMember Configuration
            builder.Entity<TournamentEntrantMember>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => new { e.TournamentEntrantId, e.AthleteId }).IsUnique();
                b.HasOne(e => e.TournamentEntrant)
                 .WithMany(te => te.Members)
                 .HasForeignKey(e => e.TournamentEntrantId)
                 .OnDelete(DeleteBehavior.Cascade);
                b.HasOne(e => e.Athlete)
                 .WithMany()
                 .HasForeignKey(e => e.AthleteId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TierThreshold Configuration
            builder.Entity<TierThreshold>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TierHandicapRule Configuration
            builder.Entity<TierHandicapRule>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => new { e.StageId, e.StrongerTier, e.WeakerTier }).IsUnique();
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Stage)
                 .WithMany()
                 .HasForeignKey(e => e.StageId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // TournamentGroup Configuration
            builder.Entity<TournamentGroup>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Stage)
                 .WithMany()
                 .HasForeignKey(e => e.StageId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // GroupMember Configuration
            builder.Entity<GroupMember>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Group)
                 .WithMany(g => g.Members)
                 .HasForeignKey(e => e.GroupId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Entrant)
                 .WithMany()
                 .HasForeignKey(e => e.EntrantId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // Match Configuration
            builder.Entity<Match>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament).WithMany().HasForeignKey(e => e.TournamentId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Stage).WithMany().HasForeignKey(e => e.StageId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Group).WithMany().HasForeignKey(e => e.GroupId).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Player1).WithMany().HasForeignKey(e => e.Player1Id).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Player2).WithMany().HasForeignKey(e => e.Player2Id).OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Winner).WithMany().HasForeignKey(e => e.WinnerId).OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
