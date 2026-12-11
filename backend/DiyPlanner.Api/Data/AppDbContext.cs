using DiyPlanner.Api.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DiyPlanner.Api.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>, IDataProtectionKeyContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<Project> Projects { get; set; }
    public DbSet<Step> Steps { get; set; }
    public DbSet<Material> Materials { get; set; }
    public DbSet<ResourceLink> ResourceLinks { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var project = modelBuilder.Entity<Project>();

        project.HasOne(p => p.User)
            .WithMany(u => u.Projects)
            .HasForeignKey(p => p.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        project.HasIndex(p => new { p.UserId, p.Category });
        project.HasIndex(p => new { p.UserId, p.Status });

        project.Property(p => p.Name).IsRequired().HasMaxLength(200);
        project.Property(p => p.Description).IsRequired(false).HasMaxLength(4000);
        project.Property(p => p.Category).IsRequired().HasMaxLength(100);
        project.Property(p => p.Status)
            .HasConversion<int>()
            .HasDefaultValue(ProjectStatus.NotStarted)
            .IsRequired();
        project.Property(p => p.CreatedAt).IsRequired().HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");
        project.Property(p => p.UpdatedAt).IsRequired().HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        // Match .NET whitespace independently of the database locale.
        const string nonWhitespacePattern =
            """U&'[^\0009-\000D\0020\0085\00A0\1680\2000-\200A\2028\2029\202F\205F\3000]'""";

        project.ToTable("Projects", table =>
        {
            table.HasCheckConstraint("CK_Projects_Name_NotBlank", $""" "Name" ~ {nonWhitespacePattern} """);
            table.HasCheckConstraint("CK_Projects_Category_NotBlank", $""" "Category" ~ {nonWhitespacePattern} """);
            table.HasCheckConstraint("CK_Projects_Status_Valid", """ "Status" BETWEEN 0 AND 3 """);
        });

        var step = modelBuilder.Entity<Step>();
        step.HasOne(s => s.Project)
            .WithMany(p => p.Steps)
            .HasForeignKey(s => s.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
        step.HasIndex(s => new { s.ProjectId, s.Position }).IsUnique();
        step.Property(s => s.Title).HasMaxLength(200);
        step.Property(s => s.Description).HasMaxLength(4000);
        step.Property(s => s.IsCompleted).HasDefaultValue(false);
        step.Property(s => s.CreatedAt).HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP");
        step.ToTable("Steps", table =>
        {
            table.HasCheckConstraint("CK_Steps_Title_NotBlank", $""" "Title" ~ {nonWhitespacePattern} """);
            table.HasCheckConstraint("CK_Steps_Position_Positive", """ "Position" > 0 """);
        });

        var material = modelBuilder.Entity<Material>();
        material.HasOne(m => m.Project)
            .WithMany(p => p.Materials)
            .HasForeignKey(m => m.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
        material.Property(m => m.Name).HasMaxLength(200);
        material.Property(m => m.Quantity).HasPrecision(10, 2);
        material.Property(m => m.EstimatedCost).HasPrecision(12, 2);
        material.Property(m => m.ActualCost).HasPrecision(12, 2);
        material.Property(m => m.IsPurchased).HasDefaultValue(false);
        material.ToTable("Materials", table =>
        {
            table.HasCheckConstraint("CK_Materials_Name_NotBlank", $""" "Name" ~ {nonWhitespacePattern} """);
            table.HasCheckConstraint("CK_Materials_Quantity_Positive", """ "Quantity" > 0 AND "Quantity" <> 'NaN'::numeric """);
            table.HasCheckConstraint("CK_Materials_EstimatedCost_NonNegative",
                """ "EstimatedCost" >= 0 AND "EstimatedCost" <> 'NaN'::numeric """);
            table.HasCheckConstraint("CK_Materials_ActualCost_NonNegative",
                """ "ActualCost" >= 0 AND "ActualCost" <> 'NaN'::numeric """);
        });

        var link = modelBuilder.Entity<ResourceLink>();
        link.HasOne(l => l.Project)
            .WithMany(p => p.ResourceLinks)
            .HasForeignKey(l => l.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);
        link.HasOne(l => l.Step)
            .WithMany(s => s.ResourceLinks)
            .HasForeignKey(l => l.StepId)
            .OnDelete(DeleteBehavior.Cascade);
        link.Property(l => l.Label).HasMaxLength(200);
        link.Property(l => l.Url).HasMaxLength(2048);
        link.ToTable("ResourceLinks", table =>
        {
            table.HasCheckConstraint("CK_ResourceLink_ExactlyOneParent",
                """ ("ProjectId" IS NOT NULL AND "StepId" IS NULL) OR ("ProjectId" IS NULL AND "StepId" IS NOT NULL) """);
            table.HasCheckConstraint("CK_ResourceLinks_Label_NotBlank", $""" "Label" ~ {nonWhitespacePattern} """);
            table.HasCheckConstraint("CK_ResourceLinks_Url_NotBlank", $""" "Url" ~ {nonWhitespacePattern} """);
        });
    }
}
