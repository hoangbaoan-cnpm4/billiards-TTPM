using Microsoft.AspNetCore.Identity;

namespace Billiards.Web.Domain.Entities
{
    public class AppUser : IdentityUser
    {
        public string? DisplayName { get; set; }
        public Guid? LinkedAthleteId { get; set; }
    }
}
