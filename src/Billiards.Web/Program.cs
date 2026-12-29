using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Security;
using Billiards.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Data.Common;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var backupOptions = builder.Configuration.GetSection(DatabaseBackupOptions.SectionName).Get<DatabaseBackupOptions>() ?? new DatabaseBackupOptions();
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
var dataProtectionApplicationName = builder.Configuration["DataProtection:ApplicationName"] ?? "Billiards.TTPM";

if (backupOptions.Enabled &&
    (string.IsNullOrWhiteSpace(dataProtectionKeysPath) || !Path.IsPathFullyQualified(dataProtectionKeysPath)))
{
    throw new InvalidOperationException("DataProtection:KeysPath must be an absolute path when database backup is enabled.");
}

if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(dataProtectionKeysPath) || !Path.IsPathFullyQualified(dataProtectionKeysPath))
        throw new InvalidOperationException("DataProtection:KeysPath must be an absolute path in Production.");

    if (string.IsNullOrWhiteSpace(backupOptions.Directory) || !Path.IsPathFullyQualified(backupOptions.Directory))
        throw new InvalidOperationException("DatabaseBackup:Directory must be an absolute path in Production.");

    if (!backupOptions.Enabled)
        throw new InvalidOperationException("DatabaseBackup:Enabled must be true in Production.");

    if (string.Equals(builder.Configuration["AllowedHosts"], "*", StringComparison.Ordinal))
        throw new InvalidOperationException("AllowedHosts must list the production hostname instead of '*'.");
}

if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    var keysDirectory = new DirectoryInfo(Path.GetFullPath(dataProtectionKeysPath));
    Directory.CreateDirectory(keysDirectory.FullName);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(keysDirectory)
        .SetApplicationName(dataProtectionApplicationName);
}

builder.Services.Configure<DatabaseBackupOptions>(builder.Configuration.GetSection(DatabaseBackupOptions.SectionName));

// Add services to the container.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Management");
    options.Conventions.AuthorizePage("/Management/Index", AuthorizationPolicies.ManagementAccess);
    options.Conventions.AuthorizeFolder("/Management/Accounts", AuthorizationPolicies.AdminOnly);
    options.Conventions.AuthorizeFolder("/Management/Athletes", AuthorizationPolicies.AdminOnly);
    options.Conventions.AuthorizeFolder("/Management/Audit", AuthorizationPolicies.AdminOnly);
    options.Conventions.AuthorizeFolder("/Management/Analytics", AuthorizationPolicies.AdminOnly);
    options.Conventions.AuthorizeFolder("/Management/Tournaments", AuthorizationPolicies.AdminOnly);
    options.Conventions.AuthorizeFolder("/Management/Matches", AuthorizationPolicies.MatchOperations);
});
builder.Services.AddSignalR();

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationPolicies.ManagementAccess, policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.Referee));
    options.AddPolicy(AuthorizationPolicies.AdminOnly, policy =>
        policy.RequireRole(AppRoles.Admin));
    options.AddPolicy(AuthorizationPolicies.MatchOperations, policy =>
        policy.RequireRole(AppRoles.Admin, AppRoles.Referee));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        if (!HttpMethods.IsPost(httpContext.Request.Method))
        {
            return RateLimitPartition.GetNoLimiter("read-request");
        }

        var path = httpContext.Request.Path;
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        if (path.StartsWithSegments("/account/login"))
        {
            return RateLimitPartition.GetFixedWindowLimiter(
                $"login:{clientIp}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        }

        if (path.StartsWithSegments("/tournaments") && path.Value?.EndsWith("/register", StringComparison.OrdinalIgnoreCase) == true)
        {
            return RateLimitPartition.GetFixedWindowLimiter(
                $"registration:{clientIp}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 5,
                    Window = TimeSpan.FromMinutes(15),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        }

        if (path.StartsWithSegments("/management/matches") && path.Value?.EndsWith("/control", StringComparison.OrdinalIgnoreCase) == true)
        {
            var operatorId = httpContext.User.Identity?.IsAuthenticated == true
                ? httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? clientIp
                : clientIp;

            return RateLimitPartition.GetFixedWindowLimiter(
                $"match-control:{operatorId}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        }

        return RateLimitPartition.GetNoLimiter("other-post-request");
    });
});

builder.Services.AddScoped<INameNormalizationService, NameNormalizationService>();
builder.Services.AddScoped<ITieringService, TieringService>();
builder.Services.AddScoped<IStandingsService, StandingsService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddSingleton<TournamentTimeZone>();
builder.Services.AddScoped<ITournamentDrawService, TournamentDrawService>();
builder.Services.AddScoped<IRatingService, RatingService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IMatchControlService, MatchControlService>();
builder.Services.AddScoped<IMatchRulesSnapshotService, MatchRulesSnapshotService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();
builder.Services.AddScoped<ITournamentArchiveService, TournamentArchiveService>();
builder.Services.AddScoped<IAthleteStatsService, AthleteStatsService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddSingleton<IMarkdownService, MarkdownService>();

if (backupOptions.Enabled)
{
    if (backupOptions.IntervalHours is < 1 or > 168)
        throw new InvalidOperationException("DatabaseBackup:IntervalHours must be between 1 and 168.");
    if (backupOptions.RetentionDays is < 1 or > 3650)
        throw new InvalidOperationException("DatabaseBackup:RetentionDays must be between 1 and 3650.");

    builder.Services.AddSingleton<DatabaseBackupStatus>();
    builder.Services.AddSingleton<BackupSnapshotService>();
    builder.Services.AddHostedService<DatabaseBackupService>();
}

builder.Services.AddHttpContextAccessor();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Configure SQLite with WAL mode
builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connection = new SqliteConnection(connectionString);
    connection.Open();
    using (var command = connection.CreateCommand())
    {
        command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        command.ExecuteNonQuery();
    }
    options.UseSqlite(connection);
});

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentity<AppUser, IdentityRole>(options => 
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
    
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 12;
    options.Password.RequiredUniqueChars = 4;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// Configure Application Cookie
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    if (!builder.Environment.IsDevelopment())
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/access-denied";
});

var healthChecks = builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();
if (backupOptions.Enabled)
{
    healthChecks.AddCheck<DatabaseBackupHealthCheck>("database-backup");
}

var appHost = builder.Build();

// Materialize the persisted key ring before the first production backup runs.
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    _ = appHost.Services.GetRequiredService<IDataProtectionProvider>()
        .CreateProtector("Billiards.TTPM.StartupKeyRing")
        .Protect("initialize");
}

// Seed Bootstrap Admin
using (var scope = appHost.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var dbContext = services.GetRequiredService<AppDbContext>();

    try
    {
        if (appHost.Environment.IsProduction())
        {
            var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();
            if (pendingMigrations.Any())
            {
                throw new InvalidOperationException(
                    $"Production database has pending migrations: {string.Join(", ", pendingMigrations)}. " +
                    "Apply them as an explicit deployment step before starting the application.");
            }
        }
        else
        {
            await dbContext.Database.MigrateAsync();
        }

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!roleResult.Succeeded)
                    throw new InvalidOperationException($"Could not create role '{roleName}': {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
            }
        }

        var adminUsername = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME");
        var adminPassword = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD");

        if (!await userManager.Users.AnyAsync())
        {
            if (string.IsNullOrWhiteSpace(adminUsername) || string.IsNullOrWhiteSpace(adminPassword))
                throw new InvalidOperationException("BOOTSTRAP_ADMIN_USERNAME and BOOTSTRAP_ADMIN_PASSWORD must be configured before the first startup.");

            var admin = new AppUser { UserName = adminUsername, EmailConfirmed = true };
            var createResult = await userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
                throw new InvalidOperationException($"Could not create bootstrap admin: {string.Join(", ", createResult.Errors.Select(error => error.Description))}");

            var addRoleResult = await userManager.AddToRoleAsync(admin, AppRoles.Admin);
            if (!addRoleResult.Succeeded)
                throw new InvalidOperationException($"Could not assign bootstrap admin role: {string.Join(", ", addRoleResult.Errors.Select(error => error.Description))}");

            appHost.Logger.LogInformation("Bootstrap admin user created successfully.");
        }
        else if (!string.IsNullOrWhiteSpace(adminUsername))
        {
            var configuredAdmin = await userManager.FindByNameAsync(adminUsername);
            if (configuredAdmin is not null && !await userManager.IsInRoleAsync(configuredAdmin, AppRoles.Admin))
            {
                var addRoleResult = await userManager.AddToRoleAsync(configuredAdmin, AppRoles.Admin);
                if (!addRoleResult.Succeeded)
                    throw new InvalidOperationException($"Could not assign configured bootstrap admin role: {string.Join(", ", addRoleResult.Errors.Select(error => error.Description))}");
            }
        }
    }
    catch (Exception ex)
    {
        appHost.Logger.LogCritical(ex, "Application startup failed while initializing database roles or bootstrap admin.");
        throw;
    }
}

// Configure the HTTP request pipeline.
appHost.UseBilliardsSecurityHeaders();

if (!appHost.Environment.IsDevelopment())
{
    appHost.UseExceptionHandler("/Error");
    appHost.UseHsts();
}

appHost.UseStatusCodePages(async statusContext =>
{
    var httpContext = statusContext.HttpContext;
    if (httpContext.Response.StatusCode != StatusCodes.Status404NotFound ||
        httpContext.Request.Path.StartsWithSegments("/not-found"))
    {
        return;
    }

    httpContext.Request.Path = "/not-found";
    httpContext.Request.QueryString = QueryString.Empty;
    httpContext.Request.Method = HttpMethods.Get;
    httpContext.SetEndpoint(null);
    httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
    await statusContext.Next(httpContext);
});
appHost.UseHttpsRedirection();
appHost.UseRouting();

appHost.UseAuthentication();
appHost.UseRateLimiter();
appHost.UseAuthorization();

appHost.MapStaticAssets();
appHost.MapRazorPages().WithStaticAssets();
appHost.MapHub<Billiards.Web.Hubs.LiveScoreHub>("/hubs/livescore");
appHost.MapHealthChecks("/healthz");

appHost.Run();

public partial class Program { }
