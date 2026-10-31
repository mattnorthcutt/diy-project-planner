using DiyPlanner.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace DiyPlanner.Api.Data;

public sealed class SeedData
{
    public const string DefaultUserId = "d7314623-67c1-4b15-9874-b9cfc75d795a";

    private readonly UserManager<ApplicationUser> userManager;

    public SeedData(UserManager<ApplicationUser> userManager, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("User seeding is available only in Development.");
        }

        this.userManager = userManager;
    }

    public async Task SeedAsync()
    {
        if (await userManager.FindByIdAsync(DefaultUserId) is not null)
        {
            return;
        }

        // This user exists only for development ownership; no login credential is created.
        var result = await userManager.CreateAsync(new ApplicationUser
        {
            Id = DefaultUserId,
            UserName = "development-user",
            Email = "development-user@example.invalid"
        });

        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Development user seeding failed: {codes}");
        }
    }
}
