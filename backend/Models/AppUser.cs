using Microsoft.AspNetCore.Identity;

namespace Backend.Models;

public class AppUser : IdentityUser<Guid>
{
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
