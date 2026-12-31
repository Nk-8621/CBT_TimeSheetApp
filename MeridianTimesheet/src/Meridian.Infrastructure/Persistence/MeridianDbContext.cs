using Meridian.Domain.Entities;
using Meridian.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Meridian.Infrastructure.Persistence;

/// <summary>
/// Maps to the EXISTING Carbynetech_* schema (created via raw SQL scripts,
/// already populated with real data) — this context does not own schema
/// creation. Do not run `dotnet ef database update` against a database that
/// already has these tables; if you add EF Core Migrations later, start
/// from a baseline migration that matches what's already there.
/// </summary>
public class MeridianDbContext(DbContextOptions<MeridianDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectType> ProjectTypes => Set<ProjectType>();
    public DbSet<ProjectTypeModuleTemplate> ProjectTypeModuleTemplates => Set<ProjectTypeModuleTemplate>();
    public DbSet<ProjectTypeTaskTemplate> ProjectTypeTaskTemplates => Set<ProjectTypeTaskTemplate>();
    public DbSet<ProjectTypeStage> ProjectTypeStages => Set<ProjectTypeStage>(); // PROJECT STAGE (Dec 2026)
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<WorkTask> Tasks => Set<WorkTask>();

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<EmployeeRole> EmployeeRoles => Set<EmployeeRole>();
    public DbSet<EmployeeDepartment> EmployeeDepartments => Set<EmployeeDepartment>();
    public DbSet<EmployeeProjectAllocation> EmployeeProjectAllocations => Set<EmployeeProjectAllocation>();

    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<LeaveRecord> LeaveRecords => Set<LeaveRecord>();

    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<UserStory> UserStories => Set<UserStory>();
    public DbSet<ProjectStoryName> ProjectStoryNames => Set<ProjectStoryName>();
    public DbSet<DayTypeOverride> DayTypeOverrides => Set<DayTypeOverride>();
    public DbSet<DayTypeRequest> DayTypeRequests => Set<DayTypeRequest>();
    public DbSet<ClientWeekOff> ClientWeekOffs => Set<ClientWeekOff>();
    public DbSet<EmployeeWeekOff> EmployeeWeekOffs => Set<EmployeeWeekOff>();
    public DbSet<WeekRecord> WeekRecords => Set<WeekRecord>();
    public DbSet<ApprovalEvent> ApprovalEvents => Set<ApprovalEvent>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<TimesheetReminderLog> TimesheetReminderLogs => Set<TimesheetReminderLog>(); // DAILY TIMESHEET REMINDER (Dec 2026)
    public DbSet<EffectiveHoursUpload> EffectiveHoursUploads => Set<EffectiveHoursUpload>(); // EFFECTIVE HOURS (Dec 2026)
    public DbSet<EmployeeEffectiveHours> EffectiveHoursRows => Set<EmployeeEffectiveHours>(); // EFFECTIVE HOURS (Dec 2026)
    public DbSet<AllocationChangeLog> AllocationChangeLogs => Set<AllocationChangeLog>(); // LEAD BILLING-TYPE CHANGE (Dec 2026)
    public DbSet<NotifyLog> NotifyLogs => Set<NotifyLog>(); // LAST NOTIFIED (Dec 2026)
    public DbSet<MonthlyBillingStatus> MonthlyBillingStatuses => Set<MonthlyBillingStatus>(); // RESOURCE UTILISATION HISTORY (Dec 2026)

	protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new DepartmentConfiguration());
        modelBuilder.ApplyConfiguration(new LocationConfiguration());
        modelBuilder.ApplyConfiguration(new AccountConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectTypeConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectTypeModuleTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectTypeTaskTemplateConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectTypeStageConfiguration()); // PROJECT STAGE (Dec 2026)
        modelBuilder.ApplyConfiguration(new ModuleConfiguration());
        modelBuilder.ApplyConfiguration(new WorkTaskConfiguration());

        modelBuilder.ApplyConfiguration(new EmployeeConfiguration());
        modelBuilder.ApplyConfiguration(new RoleConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeRoleConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeDepartmentConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeProjectAllocationConfiguration());

        modelBuilder.ApplyConfiguration(new HolidayConfiguration());
        modelBuilder.ApplyConfiguration(new LeaveRecordConfiguration());

        modelBuilder.ApplyConfiguration(new TimeEntryConfiguration());
        modelBuilder.ApplyConfiguration(new UserStoryConfiguration());
        modelBuilder.ApplyConfiguration(new ProjectStoryNameConfiguration());
        modelBuilder.ApplyConfiguration(new DayTypeOverrideConfiguration());
        modelBuilder.ApplyConfiguration(new DayTypeRequestConfiguration());
        modelBuilder.ApplyConfiguration(new ClientWeekOffConfiguration());
        modelBuilder.ApplyConfiguration(new EmployeeWeekOffConfiguration());
        modelBuilder.ApplyConfiguration(new WeekRecordConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalEventConfiguration());

        modelBuilder.ApplyConfiguration(new NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new TimesheetReminderLogConfiguration()); // DAILY TIMESHEET REMINDER (Dec 2026)
        modelBuilder.ApplyConfiguration(new EffectiveHoursUploadConfiguration()); // EFFECTIVE HOURS (Dec 2026)
        modelBuilder.ApplyConfiguration(new EmployeeEffectiveHoursConfiguration()); // EFFECTIVE HOURS (Dec 2026)
        modelBuilder.ApplyConfiguration(new AllocationChangeLogConfiguration()); // LEAD BILLING-TYPE CHANGE (Dec 2026)
        modelBuilder.ApplyConfiguration(new NotifyLogConfiguration()); // LAST NOTIFIED (Dec 2026)
        modelBuilder.ApplyConfiguration(new MonthlyBillingStatusConfiguration()); // RESOURCE UTILISATION HISTORY (Dec 2026)
	}
}
