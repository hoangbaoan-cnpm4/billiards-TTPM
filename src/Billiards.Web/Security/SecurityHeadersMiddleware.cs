using System.Security.Cryptography;

namespace Billiards.Web.Security;

public sealed class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    public const string CspNonceItemKey = "Billiards.CspNonce";

    public Task InvokeAsync(HttpContext context)
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        context.Items[CspNonceItemKey] = nonce;

        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = BuildContentSecurityPolicy(nonce, environment.IsDevelopment());
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        return next(context);
    }

    private static string BuildContentSecurityPolicy(string nonce, bool isDevelopment)
    {
        var policy = "default-src 'self'; " +
                     $"script-src 'self' 'nonce-{nonce}'; script-src-attr 'none'; " +
                     "style-src 'self' 'unsafe-inline'; " +
                     "img-src 'self' data: https:; " +
                     "font-src 'self' data:; " +
                     "connect-src 'self' ws: wss:; " +
                     "object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";

        return isDevelopment ? policy : policy + "; upgrade-insecure-requests";
    }
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseBilliardsSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();

    public static string GetCspNonce(this HttpContext context) =>
        context.Items.TryGetValue(SecurityHeadersMiddleware.CspNonceItemKey, out var value) && value is string nonce
            ? nonce
            : throw new InvalidOperationException("CSP nonce is unavailable. Register the security headers middleware before rendering Razor pages.");
}
