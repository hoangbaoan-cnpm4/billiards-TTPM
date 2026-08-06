using System.Linq;
using System.Threading.Tasks;
using Billiards.Web.Data;
using Billiards.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace Billiards.Tests.Services
{
    public class AuditLogServiceTests
    {
        private AppDbContext GetMemoryContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(databaseName: System.Guid.NewGuid().ToString())
                .Options;
            return new AppDbContext(options);
        }

        [Fact]
        public async Task LogAsync_ShouldAddLogToDatabase()
        {
            // Arrange
            using var context = GetMemoryContext();
            var mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
            // Just returning a dummy context
            mockHttpContextAccessor.Setup(a => a.HttpContext).Returns(new DefaultHttpContext());

            var service = new AuditLogService(context, mockHttpContextAccessor.Object);

            var actionName = "CreateTournament";
            var entityName = "Tournament";
            var entityId = "1";
            var details = "Created tournament XYZ";
            var userName = "Admin";

            // Act
            await service.LogAsync(actionName, entityName, entityId, details, userName);

            // Assert
            var log = await context.AuditLogs.FirstOrDefaultAsync();
            Assert.NotNull(log);
            Assert.Equal(actionName, log.Action);
            Assert.Equal(userName, log.UserName);
            Assert.Equal(details, log.Reason); // It's Reason, not Details
        }
    }
}
