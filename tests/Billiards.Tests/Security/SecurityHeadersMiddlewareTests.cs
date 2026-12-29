using Billiards.Web.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Moq;

namespace Billiards.Tests.Security;

public sealed class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task Middleware_AddsSecurityHeaders()
    {
        var environment = new Mock<IWebHostEnvironment>();
        environment.SetupGet(item => item.EnvironmentName).Returns("Production");
        environment.SetupGet(item => item.ApplicationName).Returns("Billiards.Tests");
        environment.SetupGet(item => item.ContentRootPath).Returns(Directory.GetCurrentDirectory());
        environment.SetupGet(item => item.ContentRootFileProvider).Returns(new NullFileProvider());
        environment.SetupGet(item => item.WebRootPath).Returns(Directory.GetCurrentDirectory());
        environment.SetupGet(item => item.WebRootFileProvider).Returns(new NullFileProvider());

        var context = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask, environment.Object);

        await middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
        Assert.Contains("object-src 'none'", context.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.Contains("upgrade-insecure-requests", context.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", context.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.DoesNotContain("'unsafe-eval'", context.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.Contains($"'nonce-{context.GetCspNonce()}'", context.Response.Headers.ContentSecurityPolicy.ToString());
        Assert.Contains("script-src-attr 'none'", context.Response.Headers.ContentSecurityPolicy.ToString());
    }
}
