using Billiards.Web.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Security.Claims;
using System.Text.Json;

namespace Billiards.Web.Data
{
    public class AppDbContext : IdentityDbContext<AppUser>
    {
        private static readonly string[] SensitivePropertyFragments =
            ["Password", "Token", "Stamp", "AuthenticatorKey", "RecoveryCode"];
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            IHttpContextAccessor? httpContextAccessor = null)
            : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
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
        public DbSet<MatchRack> MatchRacks { get; set; }
        public DbSet<RatingTransaction> RatingTransactions { get; set; }
        
        public DbSet<TournamentPrize> TournamentPrizes { get; set; }
        public DbSet<TournamentSponsor> TournamentSponsors { get; set; }
        public DbSet<TournamentEntrantMember> TournamentEntrantMembers { get; set; }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            var snapshots = CaptureMutationSnapshots();
            if (snapshots.Count == 0)
            {
                return base.SaveChanges(acceptAllChangesOnSuccess);
            }

            using var transaction = Database.IsRelational() && Database.CurrentTransaction is null
                ? Database.BeginTransaction()
                : null;
            try
            {
                // Two persistence passes are required (business data first so generated keys
                // are available, then audit rows). Accept the tracked changes between passes
                // to ensure the business mutation cannot be submitted twice.
                var affectedRows = base.SaveChanges(acceptAllChangesOnSuccess: true);
                AddAutomaticAuditLogs(snapshots);
                base.SaveChanges(acceptAllChangesOnSuccess: true);
                transaction?.Commit();
                return affectedRows;
            }
            catch
            {
                transaction?.Rollback();
                throw;
            }
        }

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            var snapshots = CaptureMutationSnapshots();
            if (snapshots.Count == 0)
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }

            await using var transaction = Database.IsRelational() && Database.CurrentTransaction is null
                ? await Database.BeginTransactionAsync(cancellationToken)
                : null;
            try
            {
                var affectedRows = await base.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);
                AddAutomaticAuditLogs(snapshots);
                await base.SaveChangesAsync(acceptAllChangesOnSuccess: true, cancellationToken);
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                return affectedRows;
            }
            catch
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private List<MutationSnapshot> CaptureMutationSnapshots()
        {
            var httpContext = _httpContextAccessor?.HttpContext;
            if (httpContext is null)
            {
                return [];
            }

            ChangeTracker.DetectChanges();
            return ChangeTracker.Entries()
                .Where(entry => entry.Entity is not AuditLog &&
                                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => new MutationSnapshot(
                    entry,
                    entry.State,
                    entry.State == EntityState.Added ? null : SerializeValues(entry, useOriginalValues: true),
                    entry.State == EntityState.Deleted ? null : SerializeValues(entry, useOriginalValues: false)))
                .ToList();
        }

        private void AddAutomaticAuditLogs(IEnumerable<MutationSnapshot> snapshots)
        {
            var httpContext = _httpContextAccessor?.HttpContext;
            if (httpContext is null) return;

            var user = httpContext.User;
            foreach (var snapshot in snapshots)
            {
                var (userId, userName) = ResolveAuditActor(user, snapshot);
                AuditLogs.Add(new AuditLog
                {
                    UserId = userId,
                    UserName = userName,
                    EntityType = snapshot.Entry.Metadata.ClrType.Name,
                    EntityId = GetPrimaryKey(snapshot.Entry),
                    Action = snapshot.State switch
                    {
                        EntityState.Added => "EntityCreated",
                        EntityState.Modified => "EntityUpdated",
                        EntityState.Deleted => "EntityDeleted",
                        _ => "EntityChanged"
                    },
                    OldValuesJson = snapshot.OldValuesJson,
                    NewValuesJson = snapshot.State == EntityState.Deleted
                        ? null
                        : snapshot.State == EntityState.Added
                            ? SerializeValues(snapshot.Entry, useOriginalValues: false)
                            : snapshot.NewValuesJson,
                    IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        private static (string? UserId, string UserName) ResolveAuditActor(ClaimsPrincipal user, MutationSnapshot snapshot)
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            var userName = user.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(userName))
            {
                return (userId, userName);
            }

            if (snapshot.Entry.Entity is AppUser appUser)
            {
                return (appUser.Id, string.IsNullOrWhiteSpace(appUser.UserName) ? "Anonymous" : appUser.UserName);
            }

            return (userId, "Anonymous");
        }

        private static string SerializeValues(EntityEntry entry, bool useOriginalValues)
        {
            var values = new Dictionary<string, object?>();
            foreach (var property in entry.Properties.Where(property =>
                         !SensitivePropertyFragments.Any(fragment =>
                             property.Metadata.Name.Contains(fragment, StringComparison.OrdinalIgnoreCase))))
            {
                if (entry.State == EntityState.Modified && !property.IsModified)
                {
                    continue;
                }

                values[property.Metadata.Name] = useOriginalValues
                    ? property.OriginalValue
                    : property.CurrentValue;
            }

            return JsonSerializer.Serialize(values);
        }

        private static string GetPrimaryKey(EntityEntry entry)
        {
            var primaryKey = entry.Metadata.FindPrimaryKey();
            if (primaryKey is null) return "unknown";

            return string.Join(",", primaryKey.Properties.Select(property =>
                entry.Property(property.Name).CurrentValue?.ToString() ?? "null"));
        }

        private sealed record MutationSnapshot(
            EntityEntry Entry,
            EntityState State,
            string? OldValuesJson,
            string? NewValuesJson);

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
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Athletes_GlobalRating", "\"GlobalRating\" >= 0");
                    t.HasCheckConstraint("CK_Athletes_RatedMatchCount", "\"RatedMatchCount\" >= 0");
                });
                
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
                b.HasQueryFilter(e => e.DeletedAtUtc == null);
                b.HasIndex(e => e.DeletedAtUtc);
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Tournaments_RegistrationWindow", "\"RegistrationCloseAtUtc\" >= \"RegistrationOpenAtUtc\"");
                    t.HasCheckConstraint("CK_Tournaments_MaxParticipants", "\"MaxParticipants\" IS NULL OR \"MaxParticipants\" > 0");
                    t.HasCheckConstraint("CK_Tournaments_NumberOfTiers", "\"NumberOfTiers\" > 0");
                });
            });

            // RegistrationRequest Configuration
            builder.Entity<RegistrationRequest>(b =>
            {
                b.HasKey(e => e.Id);
                b.Property(e => e.Status).IsConcurrencyToken();
                b.HasIndex(e => new { e.TournamentId, e.ExistingAthleteId })
                    .IsUnique()
                    .HasFilter("\"ExistingAthleteId\" IS NOT NULL AND \"Status\" IN (0, 1)");
                b.HasIndex(e => new { e.TournamentId, e.AthleteId })
                    .IsUnique()
                    .HasFilter("\"AthleteId\" IS NOT NULL");
                b.HasIndex(e => e.EntrantId);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.ExistingAthlete)
                 .WithMany()
                 .HasForeignKey(e => e.ExistingAthleteId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Athlete)
                 .WithMany()
                 .HasForeignKey(e => e.AthleteId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Entrant)
                 .WithMany()
                 .HasForeignKey(e => e.EntrantId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.ToTable(t => t.HasCheckConstraint(
                    "CK_RegistrationRequests_Resolution",
                    "(\"Status\" = 0 AND \"AthleteId\" IS NULL AND \"EntrantId\" IS NULL) OR " +
                    "(\"Status\" = 1 AND \"AthleteId\" IS NOT NULL AND \"EntrantId\" IS NOT NULL AND \"ReviewedAtUtc\" IS NOT NULL) OR " +
                    "(\"Status\" IN (2, 3) AND \"AthleteId\" IS NULL AND \"EntrantId\" IS NULL AND \"ReviewedAtUtc\" IS NOT NULL)"));
            });

            // TournamentStage Configuration
            builder.Entity<TournamentStage>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => new { e.TournamentId, e.Sequence }).IsUnique();
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_TournamentStages_Sequence", "\"Sequence\" > 0");
                    t.HasCheckConstraint("CK_TournamentStages_Race", "\"Race\" > 0");
                    t.HasCheckConstraint("CK_TournamentStages_MaxRace", "\"MaxRace\" IS NULL OR \"MaxRace\" >= \"Race\"");
                    t.HasCheckConstraint("CK_TournamentStages_CycleCount", "\"CycleCount\" > 0");
                    t.HasCheckConstraint("CK_TournamentStages_GroupCount", "\"GroupCount\" IS NULL OR \"GroupCount\" > 0");
                    t.HasCheckConstraint("CK_TournamentStages_AdvanceCount", "\"ParticipantsToAdvancePerGroup\" IS NULL OR \"ParticipantsToAdvancePerGroup\" > 0");
                });
            });

            // TournamentEntrant Configuration
            builder.Entity<TournamentEntrant>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_TournamentEntrants_RatingSnapshot", "\"RatingSnapshot\" IS NULL OR \"RatingSnapshot\" >= 0");
                    t.HasCheckConstraint("CK_TournamentEntrants_RatedMatchCountSnapshot", "\"RatedMatchCountSnapshot\" IS NULL OR \"RatedMatchCountSnapshot\" >= 0");
                    t.HasCheckConstraint("CK_TournamentEntrants_ProposedTier", "\"ProposedTier\" IS NULL OR \"ProposedTier\" > 0");
                    t.HasCheckConstraint("CK_TournamentEntrants_FinalTier", "\"FinalTier\" IS NULL OR \"FinalTier\" > 0");
                });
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
                b.HasIndex(e => new { e.TournamentId, e.Tier }).IsUnique();
                b.HasOne(e => e.Tournament)
                 .WithMany()
                 .HasForeignKey(e => e.TournamentId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_TierThresholds_Tier", "\"Tier\" > 0");
                    t.HasCheckConstraint("CK_TierThresholds_MinimumRating", "\"MinimumRating\" >= 0");
                });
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
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_TierHandicapRules_Tiers", "\"StrongerTier\" > 0 AND \"WeakerTier\" > 0 AND \"StrongerTier\" <= \"WeakerTier\"");
                    t.HasCheckConstraint("CK_TierHandicapRules_Handicap", "\"HandicapRacks\" >= 0");
                });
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
                b.HasIndex(e => new { e.GroupId, e.EntrantId }).IsUnique();
                b.HasOne(e => e.Group)
                 .WithMany(g => g.Members)
                 .HasForeignKey(e => e.GroupId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.Entrant)
                 .WithMany()
                 .HasForeignKey(e => e.EntrantId)
                 .OnDelete(DeleteBehavior.Restrict);
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_GroupMembers_GamesWon", "\"GamesWon\" >= 0");
                    t.HasCheckConstraint("CK_GroupMembers_GamesLost", "\"GamesLost\" >= 0");
                    t.HasCheckConstraint("CK_GroupMembers_Rank", "\"Rank\" IS NULL OR \"Rank\" > 0");
                });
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
                b.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Matches_Scores", "\"Player1Score\" >= 0 AND \"Player2Score\" >= 0");
                    t.HasCheckConstraint("CK_Matches_ActualRacks", "\"Player1ActualRacks\" >= 0 AND \"Player2ActualRacks\" >= 0");
                    t.HasCheckConstraint("CK_Matches_HandicapRacks", "\"Player1HandicapRacks\" >= 0 AND \"Player2HandicapRacks\" >= 0");
                    t.HasCheckConstraint("CK_Matches_Race", "\"RaceTo\" > 0 AND \"MaxRace\" >= \"RaceTo\"");
                    t.HasCheckConstraint("CK_Matches_DistinctPlayers", "\"Player1Id\" IS NULL OR \"Player2Id\" IS NULL OR \"Player1Id\" <> \"Player2Id\"");
                    t.HasCheckConstraint("CK_Matches_WinnerIsPlayer", "\"WinnerId\" IS NULL OR \"WinnerId\" = \"Player1Id\" OR \"WinnerId\" = \"Player2Id\"");
                    t.HasCheckConstraint("CK_Matches_Stats", "\"Player1BreakAndRun\" >= 0 AND \"Player2BreakAndRun\" >= 0 AND \"Player1HighRun\" >= 0 AND \"Player2HighRun\" >= 0 AND \"Player1Timeouts\" >= 0 AND \"Player2Timeouts\" >= 0");
                    t.HasCheckConstraint("CK_Matches_Version", "\"Version\" > 0");
                });
            });

            builder.Entity<MatchRack>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => new { e.MatchId, e.Sequence }).IsUnique();
                b.Property(e => e.VoidReason).HasMaxLength(500);
                b.Property(e => e.CreatedByUserId).HasMaxLength(450);
                b.Property(e => e.VoidedByUserId).HasMaxLength(450);
                b.HasOne(e => e.Match)
                    .WithMany(e => e.Racks)
                    .HasForeignKey(e => e.MatchId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.WinnerEntrant)
                    .WithMany()
                    .HasForeignKey(e => e.WinnerEntrantId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(e => e.BreakerEntrant)
                    .WithMany()
                    .HasForeignKey(e => e.BreakerEntrantId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<RatingTransaction>(b =>
            {
                b.HasKey(e => e.Id);
                b.HasIndex(e => new { e.MatchId, e.AthleteId }).IsUnique();
                b.HasIndex(e => new { e.AthleteId, e.CreatedAtUtc });
            });
        }
    }
}
