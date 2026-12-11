using Microsoft.AspNetCore.Identity;

namespace DiyPlanner.Api.Models;

public class ApplicationUser : IdentityUser
{
    public ICollection<Project> Projects { get; } = new List<Project>();
}
