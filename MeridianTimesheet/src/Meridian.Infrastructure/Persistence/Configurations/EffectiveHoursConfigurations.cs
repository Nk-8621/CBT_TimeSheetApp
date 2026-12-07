using Meridian.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meridian.Infrastructure.Persistence.Configurations;

/// <summary>EFFECTIVE HOURS (Dec 2026). Tables are created by
/// "Claude outputs/54_create_effective_hours.sql".</summary>
public class EffectiveHoursUploadConfiguration : IEntityTypeConfiguration<EffectiveHoursUpload>
{
    public void Configure(EntityTypeBuilder<EffectiveHoursUpload> builder)
    {
        builder.ToTable("Carbynetech_EffectiveHoursUpload");
        builder.HasKey(u => u.EffectiveHoursUploadId);
        builder.Property(u => u.FileName).HasMaxLength(260).IsRequired();
        builder.HasOne(u => u.UploadedBy).WithMany().HasForeignKey(u => u.UploadedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class EmployeeEffectiveHoursConfiguration : IEntityTypeConfiguration<EmployeeEffectiveHours>
{
    public void Configure(EntityTypeBuilder<EmployeeEffectiveHours> builder)
    {
        builder.ToTable("Carbynetech_EmployeeEffectiveHours");
        builder.HasKey(h => h.EmployeeEffectiveHoursId);
        builder.Property(h => h.Hours).HasPrecision(5, 2);
        builder.HasIndex(h => new { h.EmployeeId, h.WorkDate }).IsUnique();

        builder.HasOne(h => h.Employee).WithMany().HasForeignKey(h => h.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(h => h.Upload).WithMany().HasForeignKey(h => h.EffectiveHoursUploadId).OnDelete(DeleteBehavior.Restrict);
    }
}
