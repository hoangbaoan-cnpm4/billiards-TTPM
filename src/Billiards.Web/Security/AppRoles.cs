namespace Billiards.Web.Security;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Referee = "Referee";
    public const string Viewer = "Viewer";

    public static readonly string[] All = [Admin, Referee, Viewer];
}

public static class AuthorizationPolicies
{
    public const string ManagementAccess = "ManagementAccess";
    public const string AdminOnly = "AdminOnly";
    public const string MatchOperations = "MatchOperations";
}
