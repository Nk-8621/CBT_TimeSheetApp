using Meridian.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meridian.Infrastructure.Persistence.Configurations;

/// <summary>LAST NOTIFIED (Dec 2026): Carbynetech_NotifyLog (script 60).</summary>
public class NotifyLogConfiguration : IEntityTypeConfiguration<NotifyLog>
{
	public void Configure(EntityTypeBuilder<NotifyLog> builder)
	{
		builder.ToTable("Carbynetech_NotifyLog");
		builder.HasKey(l => l.NotifyLogId);
		builder.Property(l => l.Kind).HasMaxLength(20).IsRequired();
		builder.HasIndex(l => new { l.Kind, l.WeekStart, l.SentAt });
		builder.HasOne(l => l.Employee).WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
	}
}
