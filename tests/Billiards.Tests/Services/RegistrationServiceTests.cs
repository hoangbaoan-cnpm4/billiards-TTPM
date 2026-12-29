using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Pages.Management.Tournaments;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Billiards.Tests.Services;

public sealed class RegistrationServiceTests
{
    [Fact]
    public async Task ApproveAsync_creates_athlete_entrant_links_and_audit_atomically()
    {
        await using var fixture = await RegistrationFixture.CreateAsync();
        var request = new RegistrationRequest
        {
            TournamentId = fixture.Tournament.Id,
            PlayerName = "Nguyễn Văn A"
        };
        fixture.Context.RegistrationRequests.Add(request);
        await fixture.Context.SaveChangesAsync();

        var result = await fixture.Service.ApproveAsync(fixture.Tournament.Id, request.Id, "admin-1");

        Assert.True(result.Success, result.ErrorMessage);
        fixture.Context.ChangeTracker.Clear();
        var saved = await fixture.Context.RegistrationRequests
            .Include(item => item.Athlete)
            .Include(item => item.Entrant!)
                .ThenInclude(entrant => entrant.Members)
            .SingleAsync(item => item.Id == request.Id);
        Assert.Equal(RegistrationRequestStatus.Approved, saved.Status);
        Assert.NotNull(saved.AthleteId);
        Assert.NotNull(saved.EntrantId);
        Assert.Equal(saved.AthleteId, saved.Entrant!.Members.Single().AthleteId);
        Assert.Equal(fixture.Tournament.Id, saved.Entrant.TournamentId);
        Assert.True(await fixture.Context.AuditLogs.AnyAsync(log =>
            log.Action == "REGISTRATION_APPROVED" && log.EntityId == request.Id.ToString()));
    }

    [Fact]
    public async Task ApproveAsync_rejects_an_athlete_already_entered_in_the_tournament()
    {
        await using var fixture = await RegistrationFixture.CreateAsync();
        var athlete = CreateAthlete("Existing");
        var entrant = new TournamentEntrant { TournamentId = fixture.Tournament.Id };
        entrant.Members.Add(new TournamentEntrantMember { Athlete = athlete });
        var request = new RegistrationRequest
        {
            TournamentId = fixture.Tournament.Id,
            PlayerName = athlete.DisplayName,
            ExistingAthlete = athlete
        };
        fixture.Context.AddRange(entrant, request);
        await fixture.Context.SaveChangesAsync();

        var result = await fixture.Service.ApproveAsync(fixture.Tournament.Id, request.Id, "admin-1");

        Assert.False(result.Success);
        fixture.Context.ChangeTracker.Clear();
        Assert.Equal(RegistrationRequestStatus.Pending,
            (await fixture.Context.RegistrationRequests.FindAsync(request.Id))!.Status);
        Assert.Single(await fixture.Context.TournamentEntrants.ToListAsync());
    }

    [Fact]
    public async Task UndoApprovalAsync_removes_unused_entrant_and_resets_authoritative_links()
    {
        await using var fixture = await RegistrationFixture.CreateAsync();
        var request = new RegistrationRequest
        {
            TournamentId = fixture.Tournament.Id,
            PlayerName = "Player B"
        };
        fixture.Context.Add(request);
        await fixture.Context.SaveChangesAsync();
        Assert.True((await fixture.Service.ApproveAsync(fixture.Tournament.Id, request.Id, "admin-1")).Success);

        var result = await fixture.Service.UndoApprovalAsync(fixture.Tournament.Id, request.Id, "admin-1");

        Assert.True(result.Success, result.ErrorMessage);
        fixture.Context.ChangeTracker.Clear();
        var saved = await fixture.Context.RegistrationRequests.SingleAsync(item => item.Id == request.Id);
        Assert.Equal(RegistrationRequestStatus.Pending, saved.Status);
        Assert.Null(saved.AthleteId);
        Assert.Null(saved.EntrantId);
        Assert.Empty(await fixture.Context.TournamentEntrants.ToListAsync());
    }

    [Fact]
    public async Task Tiers_get_does_not_delete_a_legacy_ghost_entrant()
    {
        await using var fixture = await RegistrationFixture.CreateAsync();
        fixture.Context.TournamentEntrants.Add(new TournamentEntrant { TournamentId = fixture.Tournament.Id });
        await fixture.Context.SaveChangesAsync();
        var page = new TiersModel(fixture.Context, new TieringService());

        var result = await page.OnGetAsync(fixture.Tournament.Id);

        Assert.IsAssignableFrom<PageResult>(result);
        Assert.Equal(1, await fixture.Context.TournamentEntrants.CountAsync());
    }

    [Fact]
    public async Task Database_checks_reject_a_negative_athlete_rating()
    {
        await using var fixture = await RegistrationFixture.CreateAsync();
        fixture.Context.Athletes.Add(new Athlete
        {
            DisplayName = "Invalid",
            NormalizedName = "invalid",
            SearchName = "invalid",
            InternalNameKey = Guid.NewGuid().ToString("N"),
            GlobalRating = -1
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Context.SaveChangesAsync());
    }

    private static Athlete CreateAthlete(string name) => new()
    {
        DisplayName = name,
        NormalizedName = name.ToLowerInvariant(),
        SearchName = name.ToLowerInvariant(),
        InternalNameKey = Guid.NewGuid().ToString("N")
    };

    private sealed class RegistrationFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        private RegistrationFixture(
            SqliteConnection connection,
            AppDbContext context,
            Tournament tournament)
        {
            _connection = connection;
            Context = context;
            Tournament = tournament;
            Service = new RegistrationService(context, new NameNormalizationService());
        }

        public AppDbContext Context { get; }
        public Tournament Tournament { get; }
        public RegistrationService Service { get; }

        public static async Task<RegistrationFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            var context = new AppDbContext(options);
            await context.Database.EnsureCreatedAsync();
            var tournament = new Tournament
            {
                Name = "Registration Test",
                Slug = $"registration-{Guid.NewGuid():N}",
                Format = TournamentFormat.Singles,
                RegistrationOpenAtUtc = DateTime.UtcNow.AddDays(-1),
                RegistrationCloseAtUtc = DateTime.UtcNow.AddDays(1),
                NumberOfTiers = 1
            };
            context.Tournaments.Add(tournament);
            await context.SaveChangesAsync();
            return new RegistrationFixture(connection, context, tournament);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
