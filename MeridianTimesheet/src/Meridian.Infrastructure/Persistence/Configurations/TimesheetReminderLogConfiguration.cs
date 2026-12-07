using Meridian.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meridian.Infrastructure.Persistence.Configurations;

/// <summary>DAILY TIMESHEET REMINDER (Dec 2026). Table is created by
/// "Claude outputs/52_create_timesheet_reminder_log.sql".</summary>
public class TimesheetReminderLogConfiguration : IEntityTypeConfiguration<TimesheetReminderLog>
{
    public void Configure(EntityTypeBuilder<TimesheetReminderLog> builder)
    {
        builder.ToTable("Carbynetech_TimesheetReminderLog");
        builder.HasKey(r => r.TimesheetReminderLogId);
        builder.Property(r => r.SentToEmail).HasMaxLength(256).IsRequired();
        builder.HasIndex(r => new { r.EmployeeId, r.ForDate }).IsUnique();

        builder.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
