using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Domain.Enums;
using Billiards.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billiards.Tests.Integration;

public sealed class MatchControlAuthorizationTests
{
    [Fact]
    public async Task Anonymous_score_update_is_redirected_to_login_and_does_not_modify_match()
    {
        using var factory = new BilliardsWebFactory();
        var matchId = await SeedMatchAsync(factory);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["winnerEntrantId"] = "1",
            ["version"] = "1"
        });

        var response = await client.PostAsync($"/management/matches/{matchId}/control?handler=RecordRack", content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal("/account/login", response.Headers.Location!.AbsolutePath, ignoreCase: true);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedMatch = await db.Matches.SingleAsync(match => match.Id == matchId);

        Assert.Equal(0, savedMatch.Player1Score);
        Assert.Equal(0, savedMatch.Player2Score);
        Assert.Equal(MatchStatus.Scheduled, savedMatch.Status);
        Assert.Equal(1, savedMatch.Version);
    }

    [Fact]
    public async Task Viewer_cannot_access_or_update_match_control()
    {
        using var rootFactory = new BilliardsWebFactory();
        using var factory = CreateRoleAwareFactory(rootFactory);
        var matchId = await SeedMatchAsync(factory);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.RoleHeader, AppRoles.Viewer);

        var pageResponse = await client.GetAsync($"/management/matches/{matchId}/control");
        Assert.Equal(HttpStatusCode.Forbidden, pageResponse.StatusCode);

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["winnerEntrantId"] = "1",
            ["version"] = "1"
        });
        var updateResponse = await client.PostAsync($"/management/matches/{matchId}/control?handler=RecordRack", content);
        Assert.Equal(HttpStatusCode.Forbidden, updateResponse.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedMatch = await db.Matches.SingleAsync(match => match.Id == matchId);
        Assert.Equal(0, savedMatch.Player1Score);
        Assert.Equal(MatchStatus.Scheduled, savedMatch.Status);
    }

    [Fact]
    public async Task Referee_can_access_match_control_but_not_account_management()
    {
        using var rootFactory = new BilliardsWebFactory();
        using var factory = CreateRoleAwareFactory(rootFactory);
        var matchId = await SeedMatchAsync(factory);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.RoleHeader, AppRoles.Referee);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/management/matches/{matchId}/control")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/management/accounts")).StatusCode);
    }

    private static WebApplicationFactory<Program> CreateRoleAwareFactory(BilliardsWebFactory rootFactory) =>
        rootFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { });
            });
        });

    private static async Task<int> SeedMatchAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tournament = new Tournament
        {
            Name = "Authorization test",
            Slug = "authorization-test",
            GameType = PoolGameType.Pool9,
            RegistrationOpenAtUtc = DateTime.UtcNow,
            RegistrationCloseAtUtc = DateTime.UtcNow.AddDays(1)
        };
        db.Tournaments.Add(tournament);

        var playerOne = new Athlete
        {
            DisplayName = "Player one",
            NormalizedName = "player one",
            SearchName = "player one",
            InternalNameKey = "player-one"
        };
        var playerTwo = new Athlete
        {
            DisplayName = "Player two",
            NormalizedName = "player two",
            SearchName = "player two",
            InternalNameKey = "player-two"
        };
        db.Athletes.AddRange(playerOne, playerTwo);
        await db.SaveChangesAsync();

        var stage = new TournamentStage
        {
            TournamentId = tournament.Id,
            Name = "Main stage",
            Sequence = 1,
            Type = StageType.SingleElimination,
            Race = 7
        };
        var entrantOne = new TournamentEntrant { TournamentId = tournament.Id };
        entrantOne.Members.Add(new TournamentEntrantMember { AthleteId = playerOne.Id });
        var entrantTwo = new TournamentEntrant { TournamentId = tournament.Id };
        entrantTwo.Members.Add(new TournamentEntrantMember { AthleteId = playerTwo.Id });
        db.TournamentStages.Add(stage);
        db.TournamentEntrants.AddRange(entrantOne, entrantTwo);
        await db.SaveChangesAsync();

        var match = new Match
        {
            TournamentId = tournament.Id,
            StageId = stage.Id,
            Player1Id = entrantOne.Id,
            Player2Id = entrantTwo.Id,
            Status = MatchStatus.Scheduled,
            Version = 1,
            RaceTo = stage.Race,
            MaxRace = stage.MaxRace ?? stage.Race
        };
        db.Matches.Add(match);
        await db.SaveChangesAsync();

        return match.Id;
    }

    private sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "Test";
        public const string RoleHeader = "X-Test-Role";

        public TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers[RoleHeader].ToString();
            if (string.IsNullOrWhiteSpace(role))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "test-user"),
                new Claim(ClaimTypes.Name, "test-user"),
                new Claim(ClaimTypes.Role, role)
            ], SchemeName);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
        }
    }

    private sealed class BilliardsWebFactory : WebApplicationFactory<Program>
    {
        private readonly string _databasePath = Path.Combine(AppContext.BaseDirectory, $"billiards-auth-{Guid.NewGuid():N}.db");
        private readonly string? _previousConnectionString;
        private readonly string? _previousEventLogLevel;
        private readonly string? _previousBootstrapUsername;
        private readonly string? _previousBootstrapPassword;
        private readonly string? _previousEnvironment;
        private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

        public BilliardsWebFactory()
        {
            _previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
            _previousEventLogLevel = Environment.GetEnvironmentVariable("Logging__EventLog__LogLevel__Default");
            _previousBootstrapUsername = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME");
            _previousBootstrapPassword = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD");
            _previousEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", ConnectionString);
            Environment.SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", "None");
            Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME", "test-admin");
            Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD", "TestAdmin!123");
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");

        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (!disposing)
            {
                return;
            }

            foreach (var path in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (IOException)
                {
                    // The application owns the SQLite connection; an OS cleanup can remove a locked test file later.
                }
            }

            Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousConnectionString);
            Environment.SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", _previousEventLogLevel);
            Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME", _previousBootstrapUsername);
            Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD", _previousBootstrapPassword);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", _previousEnvironment);
        }
    }
}
