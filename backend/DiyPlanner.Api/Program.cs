using DiyPlanner.Api.Controllers;
using DiyPlanner.Api.Data;
using DiyPlanner.Api.Models;
using DiyPlanner.Api.Services;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Set ConnectionStrings__DefaultConnection to the PostgreSQL connection string before using the database.");
    }

    options.UseNpgsql(connectionString);
});

builder.Services.AddIdentityCore<ApplicationUser>()
    .AddEntityFrameworkStores<AppDbContext>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddScoped<ICurrentUser, SeededCurrentUser>();
    builder.Services.AddScoped<IProjectService, ProjectService>();
    builder.Services.AddScoped<IStepService, StepService>();
    builder.Services.AddScoped<IMaterialService, MaterialService>();
    builder.Services.AddScoped<IResourceLinkService, ResourceLinkService>();
    builder.Services.AddScoped<SeedData>();
}

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<SeedData>().SeedAsync();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

var controllers = app.MapControllers();
if (!app.Environment.IsDevelopment())
{
    controllers.Add(endpoint =>
    {
        if (endpoint.Metadata.OfType<ControllerActionDescriptor>().Any(
            action => action.ControllerTypeInfo.AsType() != typeof(HealthController)))
        {
            endpoint.Metadata.Add(new SuppressMatchingMetadata());
            endpoint.Metadata.Add(new SuppressLinkGenerationMetadata());
        }
    });
}

app.Run();

// Expose the application entry point to the HTTP integration test host.
public partial class Program { }
