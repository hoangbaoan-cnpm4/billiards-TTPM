using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Billiards.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Billiards.Tests.Integration;

internal sealed class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(
        AppContext.BaseDirectory,
        $"billiards-account-{Guid.NewGuid():N}.db");
    private readonly string? _previousConnectionString;
    private readonly string? _previousEventLogLevel;
    private readonly string? _previousBootstrapUsername;
    private readonly string? _previousBootstrapPassword;
    private readonly string? _previousEnvironment;

    public const string BootstrapUserName = "test-admin";
    public const string BootstrapPassword = "TestAdmin!123";

    public TestWebApplicationFactory()
    {
        _previousConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        _previousEventLogLevel = Environment.GetEnvironmentVariable("Logging__EventLog__LogLevel__Default");
        _previousBootstrapUsername = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME");
        _previousBootstrapPassword = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD");
        _previousEnvironment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", $"Data Source={_databasePath};Pooling=False");
        Environment.SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", "None");
        Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME", BootstrapUserName);
        Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD", BootstrapPassword);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = HeaderAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = HeaderAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = HeaderAuthenticationHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, HeaderAuthenticationHandler>(
                HeaderAuthenticationHandler.SchemeName,
                _ => { });
        });
    }

    public HttpClient CreateUnauthenticatedClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false
    });

    public HttpClient CreateAuthenticatedClient(string userId, string userName, string role = AppRoles.Admin)
    {
        var client = CreateUnauthenticatedClient();
        client.DefaultRequestHeaders.Add(HeaderAuthenticationHandler.UserIdHeader, userId);
        client.DefaultRequestHeaders.Add(HeaderAuthenticationHandler.UserNameHeader, userName);
        client.DefaultRequestHeaders.Add(HeaderAuthenticationHandler.RoleHeader, role);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        foreach (var path in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
                // SQLite may release its final handle just after the test host is disposed.
            }
        }

        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _previousConnectionString);
        Environment.SetEnvironmentVariable("Logging__EventLog__LogLevel__Default", _previousEventLogLevel);
        Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME", _previousBootstrapUsername);
        Environment.SetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD", _previousBootstrapPassword);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", _previousEnvironment);
    }

    private sealed class HeaderAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "TestHeader";
        public const string UserIdHeader = "X-Test-User-Id";
        public const string UserNameHeader = "X-Test-User-Name";
        public const string RoleHeader = "X-Test-Role";

        public HeaderAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var userId = Request.Headers[UserIdHeader].ToString();
            var userName = Request.Headers[UserNameHeader].ToString();
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(userName))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId),
                new(ClaimTypes.Name, userName)
            };
            var role = Request.Headers[RoleHeader].ToString();
            if (!string.IsNullOrWhiteSpace(role)) claims.Add(new Claim(ClaimTypes.Role, role));

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(principal, SchemeName)));
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = (int)HttpStatusCode.Redirect;
            Response.Headers.Location = $"/account/login?ReturnUrl={Uri.EscapeDataString(Request.Path + Request.QueryString)}";
            return Task.CompletedTask;
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = (int)HttpStatusCode.Forbidden;
            return Task.CompletedTask;
        }
    }
}
