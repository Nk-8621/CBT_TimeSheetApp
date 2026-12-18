using Meridian.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meridian.Infrastructure.Persistence.Configurations;

/// <summary>RESOURCE UTILISATION HISTORY (Dec 2026) - table created by script 63.</summary>
public class MonthlyBillingStatusConfiguration : IEntityTypeConfiguration<MonthlyBillingStatus>
{
	public void Configure(EntityTypeBuilder<MonthlyBillingStatus> builder)
	{
		builder.ToTable("Carbynetech_MonthlyBillingStatus");
		builder.HasKey(s => s.MonthlyBillingStatusId);
		builder.Property(s => s.Status).HasMaxLength(4).IsRequired();
		builder.Property(s => s.Source).HasMaxLength(20).IsRequired();
		builder.HasIndex(s => new { s.EmployeeId, s.Year, s.Month }).IsUnique();
		builder.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
	}
}
