using Billiards.Web.Data;
using Billiards.Web.Domain.Entities;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.Data.Common;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Management");
    options.Conventions.AllowAnonymousToPage("/Management/Matches/Control");
});
builder.Services.AddSignalR();

builder.Services.AddScoped<INameNormalizationService, NameNormalizationService>();
builder.Services.AddScoped<ITieringService, TieringService>();
builder.Services.AddScoped<ITournamentDrawService, TournamentDrawService>();
builder.Services.AddScoped<IRatingService, RatingService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();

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

// Configure Identity without roles
builder.Services.AddIdentity<AppUser, IdentityRole>(options => 
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
    
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;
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

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

var appHost = builder.Build();

// Seed Bootstrap Admin
using (var scope = appHost.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var userManager = services.GetRequiredService<UserManager<AppUser>>();
    var dbContext = services.GetRequiredService<AppDbContext>();

    try
    {
        dbContext.Database.Migrate(); // Auto-apply migrations

        if (!userManager.Users.Any())
        {
            var adminUser = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_USERNAME") ?? "admin";
            var adminPass = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD") ?? "Admin@123";

            if (!string.IsNullOrEmpty(adminUser) && !string.IsNullOrEmpty(adminPass))
            {
                var user = new AppUser { UserName = adminUser, EmailConfirmed = true };
                var result = userManager.CreateAsync(user, adminPass).Result;
                if (result.Succeeded)
                {
                    appHost.Logger.LogInformation("Bootstrap admin user created successfully.");
                }
                else
                {
                    appHost.Logger.LogError("Failed to create bootstrap admin user: {Errors}", string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }
    }
    catch (Exception ex)
    {
        appHost.Logger.LogWarning(ex, "Could not check for existing users. Database might not be migrated yet.");
    }
}

// Configure the HTTP request pipeline.
if (!appHost.Environment.IsDevelopment())
{
    appHost.UseExceptionHandler("/Error");
    appHost.UseHsts();
}

appHost.UseHttpsRedirection();
appHost.UseRouting();

appHost.UseAuthentication();
appHost.UseAuthorization();

appHost.MapStaticAssets();
appHost.MapRazorPages().WithStaticAssets();
appHost.MapHub<Billiards.Web.Hubs.LiveScoreHub>("/hubs/livescore");
appHost.MapHealthChecks("/healthz");

appHost.Run();
