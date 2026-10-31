using DiyPlanner.Api.Data;

namespace DiyPlanner.Api.Services;

public sealed class SeededCurrentUser : ICurrentUser
{
    public SeededCurrentUser(IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("The seeded current user is available only in Development.");
        }
    }

    public string UserId => SeedData.DefaultUserId;
}
