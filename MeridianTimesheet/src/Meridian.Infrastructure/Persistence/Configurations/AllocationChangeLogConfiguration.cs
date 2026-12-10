using Meridian.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meridian.Infrastructure.Persistence.Configurations;

/// <summary>LEAD BILLING-TYPE CHANGE (Dec 2026): Carbynetech_AllocationChangeLog (script 59).</summary>
public class AllocationChangeLogConfiguration : IEntityTypeConfiguration<AllocationChangeLog>
{
	public void Configure(EntityTypeBuilder<AllocationChangeLog> builder)
	{
		builder.ToTable("Carbynetech_AllocationChangeLog");
		builder.HasKey(l => l.AllocationChangeLogId);
		builder.Property(l => l.OldClassification).HasMaxLength(20).IsRequired();
		builder.Property(l => l.OldBillingCategory).HasMaxLength(10);
		builder.Property(l => l.NewClassification).HasMaxLength(20).IsRequired();
		builder.Property(l => l.NewBillingCategory).HasMaxLength(10);
		builder.Property(l => l.Reason).HasMaxLength(500);
		builder.HasIndex(l => new { l.EmployeeId, l.ChangedAt });

		builder.HasOne(l => l.Employee).WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
		builder.HasOne(l => l.Project).WithMany().HasForeignKey(l => l.ProjectId).OnDelete(DeleteBehavior.Restrict);
		builder.HasOne(l => l.ChangedBy).WithMany().HasForeignKey(l => l.ChangedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
	}
}
